using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;
using System.Linq;
using System.Security.Cryptography;
[assembly:AssemblyTitle("Veylisk Setup")]
class Setup
{
    const string key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Veylisk";
    static bool Same(string path)
    {
        using (var sha = SHA256.Create()) using (var f = File.OpenRead(path)) using (
            var g = Assembly.GetExecutingAssembly().GetManifestResourceStream("program.exe")) return sha
            .ComputeHash(f)
            .SequenceEqual(sha.ComputeHash(g));
    }
    static void Shortcut(string location, string exe, bool remove)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic item = shell.CreateShortcut(location);
        if (remove)
        {
            if (File.Exists(location) &&
                string.Equals(item.TargetPath, exe, StringComparison.OrdinalIgnoreCase))
                File.Delete(location);
            return;
        }
        if (File.Exists(location))
            throw new IOException("Shortcut already exists: " + location);
        item.TargetPath = exe;
        item.WorkingDirectory = Path.GetDirectoryName(exe);
        item.IconLocation = exe + ",0";
        item.Description = "Veylisk | Made with Love by Ranjeet";
        item.Save();
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool test = args.Length == 1 && args[0] == "--test";
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        try
        {
            string me = Assembly.GetExecutingAssembly().Location;
            string root = test ? Path.Combine(Environment.CurrentDirectory,
                                              "setup-test-" + Guid.NewGuid().ToString("N"))
                               : Path.Combine(Environment.GetFolderPath(
                                                  Environment.SpecialFolder.LocalApplicationData),
                                              "Programs", "Veylisk");
            string exe = Path.Combine(root, "Veylisk.exe"), helper = Path.Combine(root, "Uninstall.exe");
            string start = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                                        "Veylisk.lnk"),
                   desktop =
                       Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                                    "Veylisk.lnk");
            bool remove = string.Equals(helper, me, StringComparison.OrdinalIgnoreCase);
            if (remove)
            {
                if (!Brand.Prompt("Uninstall Veylisk?",
                                  "Remove the program and its shortcuts for this account? Your " +
                                  "appearance preference and the uninstall helper will remain.",
                                  "Uninstall"))
                    return 0;
                if (File.Exists(exe))
                {
                    if (!Same(exe))
                        throw new IOException("Installed executable changed. Removal stopped.");
                    File.Delete(exe);
                }
                Shortcut(start, exe, true);
                Shortcut(desktop, exe, true);
                using (var k = Registry.CurrentUser.OpenSubKey(
                           key)) if (k == null ||
                                     !string.Equals(k.GetValue("InstallLocation") as string, root,
                                                    StringComparison.OrdinalIgnoreCase)) return 0;
                Registry.CurrentUser.DeleteSubKey(key, false);
                return 0;
            }
            if (!test &&
                !Brand.Prompt("Install Veylisk 2.3.1",
                              "Install for this Windows account and add a Start menu shortcut?\n\n" + root +
                                  "\n\nEarlier DiskCleaner editions will remain available.",
                              "Install"))
                return 0;
            if (!test)
            {
                using (var k = Registry.CurrentUser.OpenSubKey(key)) if (
                    k != null || File.Exists(start) ||
                    File.Exists(exe)) throw new IOException("Veylisk is already installed or a shortcut " +
                                                            "exists. Close the app and uninstall the " +
                                                            "previous Veylisk version before installing.");
            }
            Directory.CreateDirectory(root);
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Choose a local installation folder.");
            if (File.Exists(helper) && !File.ReadAllBytes(helper).SequenceEqual(File.ReadAllBytes(me)))
                throw new IOException("An existing helper belongs to another build. No files replaced.");
            using (var src = Assembly.GetExecutingAssembly().GetManifestResourceStream(
                       "program.exe")) using (var output = new FileStream(exe, FileMode.CreateNew))
                src.CopyTo(output);
            if (!Same(exe))
                throw new IOException("Installed copy failed verification.");
            if (!File.Exists(helper))
                File.Copy(me, helper);
            if (test)
            {
                using (var proc = Process.Start(exe, "--test"))
                {
                    proc.WaitForExit();
                    return proc.ExitCode;
                }
            }
            using (var k = Registry.CurrentUser.CreateSubKey(key))
            {
                k.SetValue("DisplayName", "Veylisk");
                k.SetValue("Publisher", "Ranjeet");
                k.SetValue("DisplayVersion", "2.3.1");
                k.SetValue("DisplayIcon", exe + ",0");
                k.SetValue("InstallLocation", root);
                k.SetValue("UninstallString", "\"" + helper + "\" /remove");
                k.SetValue("InstallDate", DateTime.Today.ToString("yyyyMMdd"));
                k.SetValue("EstimatedSize",
                           (int)((new FileInfo(exe).Length + new FileInfo(helper).Length + 1023) / 1024),
                           RegistryValueKind.DWord);
            }
            Shortcut(start, exe, false);
            if (!File.Exists(desktop) &&
                Brand.Prompt("Veylisk is installed", "Add a Veylisk shortcut to your desktop as well?",
                             "Add shortcut"))
                Shortcut(desktop, exe, false);
            Process.Start(exe);
            return 0;
        }
        catch (Exception e)
        {
            if (test)
                File.WriteAllText("setup-error.txt", e.ToString());
            else
                Brand.Prompt("Veylisk Setup", e.Message);
            return 1;
        }
    }
}
