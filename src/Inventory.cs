using System;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;
using System.Management;
using System.Text.RegularExpressions;
using System.Threading;

class Product
{
    public string Name { get; set; }
    public string Publisher { get; set; }
    public string Version { get; set; }
    public string Location { get; set; }
    public string Installed { get; set; }
    public long MB { get; set; }
    public string Key, Id, Family;
    public bool Protected;
    public RegistryHive Hive;
    public RegistryView View;
    public bool MSI;
    public RegistryKey Open()
    {
        using (var h = RegistryKey.OpenBaseKey(Hive, View)) return h.OpenSubKey(Key);
    }
    public bool Present()
    {
        if (Family != null)
            return Cleaner.PackagePresent(this);
        using (var k = Open()) return k != null;
    }
}
class Launch
{
    public string Name { get; set; }
    public string Source { get; set; }
    public string Command { get; set; }
    public string Path;
    public RegistryHive Hive;
    public RegistryView View;
}
partial class Cleaner
{
    const string Uninstall = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
    static readonly RegistryHive[] Hives = { RegistryHive.LocalMachine, RegistryHive.CurrentUser };
    static readonly RegistryView[] Views = { RegistryView.Registry64, RegistryView.Registry32 };
    static string Val(RegistryKey k, string n)
    {
        return Convert.ToString(k.GetValue(n, "")).Trim();
    }
    static List<Product> Products(List<string> warnings)
    {
        var result = new List<Product>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var h in Hives)
            foreach (var v in Views)
                try
                {
                    using (var root = RegistryKey.OpenBaseKey(h, v)) using (var k =
                                                                                root.OpenSubKey(Uninstall))
                    {
                        if (k == null)
                            continue;
                        foreach (string id in k.GetSubKeyNames())
                            try
                            {
                                using (var a = k.OpenSubKey(id))
                                {
                                    string n = Val(a, "DisplayName");
                                    if (n == "" ||
                                        !ids.Add(h + "|" +
                                                 (h == RegistryHive.CurrentUser ? "" : v.ToString()) + "|" +
                                                 id + "|" + n))
                                        continue;
                                    long sz;
                                    long.TryParse(Val(a, "EstimatedSize"), out sz);
                                    string date = Val(a, "InstallDate");
                                    DateTime d;
                                    if (DateTime.TryParseExact(date, "yyyyMMdd", null,
                                                               System.Globalization.DateTimeStyles.None,
                                                               out d))
                                        date = d.ToString("yyyy-MM-dd");
                                    result.Add(new Product {
                                        Name = n, Publisher = Val(a, "Publisher"),
                                        Location = Val(a, "InstallLocation").Trim('"').TrimEnd('\\'),
                                        Installed = date, MB = Math.Max(0, sz / 1024),
                                        Version = Val(a, "DisplayVersion"), Hive = h, View = v,
                                        Key = Uninstall + "\\" + id, Id = id,
                                        Protected = Val(a, "SystemComponent") == "1",
                                        MSI = Val(a, "WindowsInstaller") == "1" &&
                                              Regex.IsMatch(id, @"^\{[\da-fA-F]{8}(-[\da-fA-F]{4}){3}-[" +
                                                                @"\da-fA-F]{12}\}$")
                                    });
                                }
                            }
                            catch (Exception e)
                            {
                                warnings.Add(id + " " + e.Message);
                            }
                    }
                }
                catch (Exception e)
                {
                    warnings.Add(e.Message);
                }
        Packages(result, warnings);
        return result.OrderBy(x => x.Name).ToList();
    }
    static List<Launch> Startup(List<string> warn)
    {
        var a = new List<Launch>();
        foreach (var h in Hives)
            foreach (var v in Views)
                foreach (string path in new[] { @"Software\Microsoft\Windows\CurrentVersion\Run",
                                                @"Software\Microsoft\Windows\CurrentVersion\RunOnce" })
                    try
                    {
                        using (var b = RegistryKey.OpenBaseKey(h, v)) using (var k = b.OpenSubKey(path))
                        {
                            if (k != null)
                                foreach (var n in k.GetValueNames())
                                {
                                    string command = Val(k, n);
                                    if (!a.Any(x => x.Name == n && x.Command == command && x.Hive == h &&
                                                    x.Path == path))
                                        a.Add(new Launch { Name = n, Command = command,
                                                           Source = h + " " + v + " " +
                                                                    System.IO.Path.GetFileName(path),
                                                           Hive = h, View = v, Path = path });
                                }
                        }
                    }
                    catch (Exception e)
                    {
                        warn.Add(e.Message);
                    }
        return a;
    }
    static bool SafeName(string n)
    {
        return n != null && n.Length >= 3 && n == n.Trim(' ', '.') &&
               n.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 &&
               !Regex.IsMatch(
                   n,
                   @"^(Windows|Microsoft|Packages|Programs|Temp|System|Common " +
                   @"Files|Users|Public|Default|Documents|Google|Packages|Application " +
                   @"Data|Shared|Cache|Logs|Local|Desktop|Downloads|Music|Videos|Pictures|ProgramData|" +
                   @"Microsoft.NET|Adobe|Common|Start Menu|AppData|Roaming|LocalLow|System32|OneDrive)$",
                   RegexOptions.IgnoreCase);
    }
    static bool Equal(string a, string b)
    {
        return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
    static bool Below(string f, string root)
    {
        return !string.IsNullOrEmpty(root) &&
               f.StartsWith(root.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    }
    static bool Dedicated(Product p, List<Product> apps)
    {
        string l = p.Location;
        if (string.IsNullOrEmpty(l) || !SafeName(p.Name) || !Equal(Path.GetFileName(l), p.Name) ||
            !Local(l))
            return false;
        return new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                       Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                       Path.Combine(local, "Programs") }
                   .Any(r => !string.IsNullOrEmpty(r) && Equal(Path.GetDirectoryName(l), r)) &&
               !apps.Any(a => a != p &&
                              (Equal(a.Location, l) || Below(a.Location, l) || Below(l, a.Location)));
    }
    static bool Related(string cmd, Product p)
    {
        if (string.IsNullOrWhiteSpace(cmd) || string.IsNullOrWhiteSpace(p.Location))
            return false;
        string s = Environment.ExpandEnvironmentVariables(cmd.Trim());
        int end = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        if (end < 0)
            return false;
        string exe = s.Substring(0, end + 4).TrimStart('"');
        return Local(exe) && Below(exe, p.Location);
    }
    static void Tasks(dynamic folder, Product p, Audit a)
    {
        foreach (dynamic task in folder.GetTasks(0))
        {
            a.Token.ThrowIfCancellationRequested();
            try
            {
                foreach (dynamic action in task.Definition.Actions)
                    if (action.Type == 0 && Related((string)action.Path, p))
                        a.Note("Scheduled tasks", task.Path);
            }
            catch (Exception e)
            {
                a.Warn.Add(e.Message);
            }
        }
        foreach (dynamic sub in folder.GetFolders(0))
            Tasks(sub, p, a);
    }
    static void Integrations(Product p, Audit a)
    {
        a.Note("Registration",
               p.Hive + " " + p.View + " " + p.Key + (p.Present() ? "  (present)" : "  (absent)"));
        foreach (var h in Hives)
            foreach (var v in Views)
                try
                {
                    using (var b = RegistryKey.OpenBaseKey(
                               h, v)) foreach (string n in Candidates(p)) using (var k =
                                                                                     b.OpenSubKey(
                                                                                         @"Software\" + n))
                    {
                        if (k != null)
                            a.Note("Software keys", h + " " + v + @"\Software\" + n);
                    }
                }
                catch (Exception e)
                {
                    a.Warn.Add(e.Message);
                }
        foreach (var x in Startup(a.Warn))
            if (Related(x.Command, p) || Equal(x.Name, p.Name))
            {
                a.Note("Startup", x.Source + "  " + x.Name + "  " + x.Command);
                if (Related(x.Command, p))
                    a.Starts.Add(x);
            }
        if (string.IsNullOrEmpty(p.Location))
        {
            a.Warn.Add("Missing install path. Executable associations unavailable.");
            return;
        }
        try
        {
            using (var query = new ManagementObjectSearcher("SELECT Name,PathName,State FROM " +
                                                            "Win32_Service")) using (
                var results =
                    query.Get()) foreach (ManagementObject s in
                                              results) if (Related(Convert.ToString(s["PathName"]), p))
                a.Note("Services", s["Name"] + "  " + s["State"] + "  " + s["PathName"]);
        }
        catch (Exception e)
        {
            a.Warn.Add("Services: " + e.Message);
        }
        try
        {
            dynamic t = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service"));
            t.Connect();
            Tasks(t.GetFolder(@"\"), p, a);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            a.Warn.Add("Tasks: " + e.Message);
        }
        foreach (var proc in Process.GetProcesses())
            using (proc)
            try
            {
                if (Below(proc.MainModule.FileName, p.Location))
                    a.Note("Running", proc.ProcessName + "  PID " + proc.Id);
            }
            catch (System.ComponentModel.Win32Exception)
            {
            }
            catch (InvalidOperationException)
            {
            }
        try
        {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            foreach (string root in new[] {
                         Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                         Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
                         Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
                         Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
                         Path.Combine(roam,
                                      @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar")
                     })
                if (Directory.Exists(root) && Local(root))
                    foreach (var f in Files(root, a))
                    {
                        if (!Equal(f.Extension, ".lnk"))
                            continue;
                        try
                        {
                            string target = shell.CreateShortcut(f.FullName).TargetPath;
                            if (Related(target, p))
                                a.Add("Shortcuts", f, root, false);
                        }
                        catch (Exception e)
                        {
                            a.Warn.Add(e.Message);
                        }
                    }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception e)
        {
            a.Warn.Add("Shortcuts: " + e.Message);
        }
    }
    static IEnumerable<string> Candidates(Product p)
    {
        if (!SafeName(p.Name))
            yield break;
        yield return p.Name;
        if (SafeName(p.Publisher) && !Equal(p.Publisher, p.Name))
            yield return Path.Combine(p.Publisher, p.Name);
    }
}
