using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Management;
using System.ServiceProcess;
using Microsoft.Win32;
using System.Windows;
using System.Security.AccessControl;
partial class Cleaner
{
    static string Target(string cmd)
    {
        string s = Environment.ExpandEnvironmentVariables(cmd.Trim());
        int end = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return end < 0 ? "" : s.Substring(0, end + 4).TrimStart('"');
    }
    static bool Gone(string path)
    {
        if (!Local(path))
            return false;
        try
        {
            File.GetAttributes(path);
            return false;
        }
        catch (FileNotFoundException)
        {
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
        catch
        {
            return false;
        }
    }
    void Orphans()
    {
        if (current.Present() || !Dedicated(current, apps))
        {
            status.Text = "Requires an absent registration and a unique dedicated install folder.";
            return;
        }
        var errors = new List<string>();
        var now = Products(errors);
        if (errors.Count != 0 ||
            now.Any(p => Equal(p.Name, current.Name) || Equal(p.Location, current.Location) ||
                         Below(p.Location, current.Location)))
            throw new IOException("Registration or folder ownership could not be verified.");
        var list = audit.Starts
                       .Where(x => x.Hive == RegistryHive.CurrentUser && Related(x.Command, current) &&
                                   Gone(Target(x.Command)))
                       .ToList();
        if (list.Count == 0)
        {
            status.Text = "No orphaned per-user startup commands verified.";
            return;
        }
        int count = 0;
        foreach (var x in list)
        {
            if (!Yes("Remove this orphaned per-user startup value?\n" + x.Source + "\n" + x.Name + "\n" +
                     x.Command))
                continue;
            try
            {
                using (var h = RegistryKey.OpenBaseKey(x.Hive, x.View)) using (
                    var k = h.OpenSubKey(x.Path, true))
                {
                    if (k == null || !Equal(Val(k, x.Name), x.Command) || !Gone(Target(x.Command)) ||
                        current.Present())
                        throw new IOException("Startup value or app changed.");
                    k.DeleteValue(x.Name, true);
                    if (k.GetValue(x.Name) != null)
                        throw new IOException("Value still present.");
                    count++;
                }
            }
            catch (Exception ex)
            {
                errors.Add(ex.Message);
            }
        }
        status.Text =
            count + " startup values removed • 0 keys removed. " + string.Join(" ", errors.Take(2));
    }
    static bool OwnedBinary(string exe, Product p)
    {
        if (!Local(exe) || !Below(exe, p.Location) || !File.Exists(exe) || !Plain(exe) ||
            !Equal(Path.GetExtension(exe), ".exe") || string.IsNullOrWhiteSpace(p.Publisher))
            return false;
        var meta = FileVersionInfo.GetVersionInfo(exe);
        return Equal(meta.CompanyName, p.Publisher) && Equal(meta.ProductName, p.Name);
    }
    static void CloseOwned(Product p, List<Product> inventory)
    {
        if (!Dedicated(p, inventory) || !Directory.Exists(p.Location) || !Plain(p.Location))
            return;
        var self = Process.GetCurrentProcess();
        var matched = new List<Process>();
        foreach (var proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id != self.Id && proc.SessionId == self.SessionId &&
                    OwnedBinary(proc.MainModule.FileName, p))
                    matched.Add(proc);
                else
                    proc.Dispose();
            }
            catch (System.ComponentModel.Win32Exception)
            {
                proc.Dispose();
            }
            catch (InvalidOperationException)
            {
                proc.Dispose();
            }
        }
        try
        {
            foreach (var proc in matched)
                if (!proc.HasExited && proc.MainWindowHandle != IntPtr.Zero)
                    proc.CloseMainWindow();
            foreach (var proc in matched)
            {
                if (proc.HasExited || proc.WaitForExit(3500))
                    continue;
                string path = proc.MainModule.FileName;
                if (!OwnedBinary(path, p) ||
                    !Yes("This app process is still running. Force-close it? Unsaved work may be lost.\n" +
                         path + "\nPID " + proc.Id))
                    throw new IOException("Process still running. Uninstall stopped.");
                if (!proc.HasExited && OwnedBinary(proc.MainModule.FileName, p))
                {
                    proc.Kill();
                    if (!proc.WaitForExit(5000))
                        throw new IOException("Process did not stop.");
                }
            }
        }
        finally
        {
            foreach (var x in matched)
                x.Dispose();
            self.Dispose();
        }
    }
    static List<string> ServiceList(Product p, List<Product> inventory)
    {
        var result = new List<string>();
        if (!Dedicated(p, inventory) || !Directory.Exists(p.Location) || !Plain(p.Location))
            return result;
        using (var q = new ManagementObjectSearcher("SELECT Name,PathName,State,ServiceType FROM " +
                                                    "Win32_Service WHERE State='Running'")) using (
            var rows = q.Get()) foreach (ManagementObject r in rows)
        {
            string cmd = Convert.ToString(r["PathName"]);
            if (!Related(cmd, p) || !OwnedBinary(Target(cmd), p) ||
                !Equal(Convert.ToString(r["ServiceType"]), "Own Process"))
                continue;
            using (var sc = new ServiceController(
                       Convert.ToString(r["Name"]))) if (sc.CanStop && sc.DependentServices.Length == 0)
                result.Add(sc.ServiceName);
        }
        return result;
    }
    static void StopOwned(Product p, List<Product> inventory, List<string> stopped)
    {
        foreach (string name in ServiceList(p, inventory))
        {
            if (!Yes("Temporarily stop this dedicated service before uninstall?\n" + name +
                     "\nIt will not be disabled."))
                throw new IOException("Service stop declined.");
            using (var sc = new ServiceController(name))
            {
                if (sc.Status != ServiceControllerStatus.Running ||
                    !ServiceList(p, inventory).Contains(name))
                    throw new IOException("Service state changed.");
                sc.Stop();
                stopped.Add(name);
                sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15));
            }
        }
    }
    static void Restart(List<string> stopped)
    {
        foreach (var name in stopped)
            try
            {
                using (var sc = new ServiceController(name))
                {
                    if (sc.Status == ServiceControllerStatus.Stopped)
                        sc.Start();
                }
            }
            catch (Exception e)
            {
                Brand.Prompt("Service restart failed", "Could not restart " + name + ": " + e.Message);
            }
    }
    void EmptyKeys()
    {
        var warnings = new List<string>();
        var now = Products(warnings);
        if (current.Present() || warnings.Count != 0 || now.Any(p => Equal(p.Name, current.Name)) ||
            !SafeName(current.Name) || !Dedicated(current, apps))
            throw new IOException("Requires a verified absent app with a unique dedicated install path.");
        int count = 0;
        foreach (string n in Candidates(current))
        {
            string path = @"Software\" + n;
            using (var key = Registry.CurrentUser.OpenSubKey(path))
            {
                if (key == null || key.ValueCount != 0 || key.SubKeyCount != 0)
                    continue;
            }
            if (!Yes("Permanently remove this empty key?\nHKCU\\" + path))
                continue;
            using (var key = Registry.CurrentUser.OpenSubKey(path))
            {
                if (key == null || key.ValueCount != 0 || key.SubKeyCount != 0 || current.Present())
                    continue;
            }
            Registry.CurrentUser.DeleteSubKey(path, false);
            using (var check = Registry.CurrentUser.OpenSubKey(path))
            {
                if (check == null)
                    count++;
            }
        }
        status.Text = count + " empty registry keys removed. Non-empty and machine-wide keys retained.";
    }
}
