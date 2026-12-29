using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text;
using System.Text.RegularExpressions;
class Sample
{
    public string Path, Root;
    public long Size, Time;
    public bool Can;
}
class Audit
{
    public CancellationToken Token;
    public List<string> Warn = new List<string>();
    public List<Launch> Starts = new List<Launch>();
    public Dictionary<string, List<Sample>> Items = new Dictionary<string, List<Sample>>();
    public HashSet<string> Seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    public List<Sample> Group(string name)
    {
        if (!Items.ContainsKey(name))
            Items[name] = new List<Sample>();
        return Items[name];
    }
    public void Note(string key, string text)
    {
        Group(key).Add(new Sample { Path = text });
    }
    public void Add(string key, FileInfo f, string root, bool can)
    {
        if (Seen.Count >= 250000)
            throw new InvalidOperationException("Scan limit reached. No deletion allowed.");
        if (!Seen.Add(f.FullName))
            return;
        Group(key).Add(new Sample { Path = f.FullName, Root = root, Size = f.Length,
                                    Time = f.LastWriteTimeUtc.Ticks, Can = can && Cleaner.Eligible(f) });
    }
}
partial class Cleaner
{
    static string home = Environment.GetEnvironmentVariable("USERPROFILE") ?? "",
                  local = Path.Combine(home, @"AppData\Local"),
                  roam = Path.Combine(home, @"AppData\Roaming");
    static string Size(long n)
    {
        int i = 0;
        double d = n;
        while (d >= 1024 && i < 4)
        {
            d /= 1024;
            i++;
        }
        return d.ToString("0.##") + " " + new[] { "B", "KB", "MB", "GB", "TB" }[i];
    }
    static bool Local(string path)
    {
        try
        {
            return !string.IsNullOrEmpty(path) && Regex.IsMatch(path, @"^[a-zA-Z]:\\") &&
                   !path.Substring(2).Contains(":") && Equal(Path.GetFullPath(path), path) &&
                   new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Fixed;
        }
        catch
        {
            return false;
        }
    }
    static bool Plain(string path)
    {
        if (!Local(path))
            return false;
        for (string p = path; p != null; p = Path.GetDirectoryName(p))
            if ((File.GetAttributes(p) & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0)
                return false;
        return true;
    }
    public static bool Eligible(FileInfo f)
    {
        return (f.Attributes & (FileAttributes.ReadOnly | FileAttributes.System | FileAttributes.Hidden |
                                FileAttributes.ReparsePoint | FileAttributes.Offline)) == 0 &&
               !Regex.IsMatch(f.Extension,
                              @"^\.(dll|sys|exe|ocx|drv|msi|cat|inf|com|bat|cmd|ps1|vbs|lnk|reg|docx?|" +
                              @"xlsx?|pptx?|pdf|pst|ost|kdbx|pem|key|mp4|jpg|png|zip|bak|sqlite|db)$",
                              RegexOptions.IgnoreCase);
    }
    static IEnumerable<FileInfo> Files(string root, Audit a)
    {
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            a.Token.ThrowIfCancellationRequested();
            string d = stack.Pop();
            FileSystemInfo[] entries;
            try
            {
                if (!Plain(d))
                {
                    a.Warn.Add("Skipped link or nonlocal folder " + d);
                    continue;
                }
                entries = new DirectoryInfo(d).GetFileSystemInfos();
            }
            catch (Exception e)
            {
                a.Warn.Add(e.Message);
                continue;
            }
            foreach (var entry in entries)
            {
                a.Token.ThrowIfCancellationRequested();
                try
                {
                    if ((entry.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) != 0)
                    {
                        a.Warn.Add("Skipped " + entry.FullName);
                        continue;
                    }
                }
                catch (Exception e)
                {
                    a.Warn.Add(e.Message);
                    continue;
                }
                if (entry is DirectoryInfo)
                    stack.Push(entry.FullName);
                else
                    yield return (FileInfo)entry;
            }
        }
    }
    static void ScanDir(Audit a, string category, string root, bool eligible, bool old = false,
                        bool split = false)
    {
        if (!Local(root) || !Directory.Exists(root))
            return;
        a.Group(category);
        foreach (var f in Files(root, a))
            try
            {
                string label = category;
                bool can = eligible;
                if (split)
                {
                    string rel = f.FullName.Substring(root.Length);
                    bool cache =
                        Regex.IsMatch(rel, @"\\(Cache|Code Cache|GPUCache|Temp|Logs|CrashDumps|Caches)\\",
                                      RegexOptions.IgnoreCase) ||
                        Regex.IsMatch(f.Extension, @"^\.(log|tmp|dmp)$", RegexOptions.IgnoreCase);
                    can &= cache;
                    if (cache)
                        label += " • cache, logs & temp";
                }
                if (old)
                    can &= f.LastWriteTimeUtc < DateTime.UtcNow.AddDays(-7);
                a.Add(label, f, root, can);
            }
            catch (IOException e)
            {
                a.Warn.Add(e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                a.Warn.Add(e.Message);
            }
    }
    static Audit Inspect(Product p, List<Product> apps, CancellationToken token)
    {
        var a = new Audit { Token = token };
        if (p.Family != null)
        {
            a.Note("Package", p.Id + (p.Present() ? " (registered)" : " (absent)"));
            ScanDir(a, "Package files", p.Location, false);
            ScanDir(a, "Current account data", Path.Combine(local, "Packages", p.Family), false);
            return a;
        }
        bool unique = !apps.Any(x => x != p && Equal(x.Name, p.Name));
        if (!string.IsNullOrEmpty(p.Location) && Local(p.Location) &&
            SafeName(Path.GetFileName(p.Location)) && p.Location.Length > 4 &&
            !Below(p.Location, Environment.GetFolderPath(Environment.SpecialFolder.Windows)))
            ScanDir(a, "Installation", p.Location, false);
        foreach (string name in Candidates(p))
        {
            ScanDir(a, "Local", Path.Combine(local, name), unique, false, true);
            ScanDir(a, "Roaming", Path.Combine(roam, name), unique, false, true);
            ScanDir(a, "LocalLow", Path.Combine(home, @"AppData\LocalLow", name), unique, false, true);
            ScanDir(a, "ProgramData",
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
                                 name),
                    false);
            ScanDir(a, "Documents", Path.Combine(home, "Documents", name), false);
            ScanDir(a, "User folder", Path.Combine(home, name), false);
            ScanDir(a, "Temp", Path.Combine(local, "Temp", name), unique, true);
        }
        Integrations(p, a);
        return a;
    }
    static Audit Junk(CancellationToken token)
    {
        var a = new Audit { Token = token };
        ScanDir(a, "User temp • older than 7 days eligible", Path.Combine(local, "Temp"), true, true);
        foreach (string vendor in new[] { @"Google\Chrome", @"Microsoft\Edge", @"Mozilla\Firefox" })
        {
            string root =
                Path.Combine(local, vendor, vendor.StartsWith("Mozilla") ? "Profiles" : "User Data");
            try
            {
                if (!Directory.Exists(root) || !Plain(root))
                    continue;
                foreach (string profile in Directory.GetDirectories(root))
                {
                    if (!vendor.StartsWith("Mozilla") &&
                        !Regex.IsMatch(Path.GetFileName(profile), @"^(Default|Profile \d+)$"))
                        continue;
                    foreach (string c in vendor.StartsWith("Mozilla")
                                 ? new[] { "cache2" }
                                 : new[] { "Cache", "Code Cache", "GPUCache" })
                        ScanDir(a, vendor.Split('\\')[1] + " cache", Path.Combine(profile, c), true);
                }
            }
            catch (IOException e)
            {
                a.Warn.Add(e.Message);
            }
            catch (UnauthorizedAccessException e)
            {
                a.Warn.Add(e.Message);
            }
        }
        string exp = Path.Combine(local, @"Microsoft\Windows\Explorer");
        if (Directory.Exists(exp) && Plain(exp))
            foreach (string f in Directory.GetFiles(exp, "thumbcache_*.db"))
                a.Add("Thumbnail cache • Windows managed", new FileInfo(f), exp, false);
        ScanDir(a, "Update cache • Windows managed",
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                             @"SoftwareDistribution\Download"),
                false);
        return a;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Info
    {
        public uint attrs, cl, ch, al, ah, wl, wh, vol, hi, lo, links, indexHi, indexLo;
    }
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security,
                                            uint disposition, uint flags, IntPtr template);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool GetFileInformationByHandle(SafeFileHandle h, out Info info);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetFinalPathNameByHandle(SafeFileHandle h, StringBuilder b, uint n, uint flags);
    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool SetFileInformationByHandle(SafeFileHandle h, int kind, ref int value, uint size);
    static void DeleteChecked(Sample s)
    {
        if (!s.Can || !Below(s.Root, Path.Combine(home, "AppData")) || !Below(s.Path, s.Root) ||
            !Plain(s.Path) || !Eligible(new FileInfo(s.Path)))
            throw new IOException("Protected or changed");
        using (var h = CreateFile(s.Path, 0x10080, 0, IntPtr.Zero, 3, 0x00200000, IntPtr.Zero))
        {
            if (h.IsInvalid)
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            Info i;
            var b = new StringBuilder(32768);
            uint n = GetFinalPathNameByHandle(h, b, 32768, 0);
            if (n == 0 || n >= 32768 || !Equal(b.ToString(), @"\\?\" + s.Path) ||
                !GetFileInformationByHandle(h, out i) || i.links != 1 || (i.attrs & 0x1417) != 0 ||
                (((long)i.hi << 32) | i.lo) != s.Size ||
                DateTime.FromFileTimeUtc(((long)i.wh << 32) | i.wl).Ticks != s.Time)
                throw new IOException("Changed or shared file");
            int yes = 1;
            if (!SetFileInformationByHandle(h, 4, ref yes, 4))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
        }
        if (File.Exists(s.Path))
            throw new IOException("File still present");
    }
}
