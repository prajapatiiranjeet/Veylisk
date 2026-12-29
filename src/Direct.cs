using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Windows.Management.Deployment;
using Windows.ApplicationModel;
using System.Windows;
using System.Reflection;

partial class Cleaner
{
    static bool Denied93(string log, string file)
    {
        var lines = log.Split('\n');
        string process = null;
        bool denied = false;
        foreach (var line in lines)
        {
            var m = Regex.Match(line, @"^\[(\d+):");
            if (!m.Success)
                continue;
            if (line.Contains("Command Line: "))
            {
                process = line.IndexOf(file, StringComparison.OrdinalIgnoreCase) >= 0 &&
                                  line.Contains(" --uninstall ") && line.Contains(" --msedge ")
                              ? m.Groups[1].Value
                              : null;
                denied = false;
            }
            if (m.Groups[1].Value == process &&
                line.Contains("Uninstall was blocked for this product: 93."))
                denied = true;
        }
        return denied;
    }
    static bool LastBlocked(string file)
    {
        try
        {
            string log = Path.Combine(Path.GetTempPath(), "msedge_installer.log");
            if (!File.Exists(log) || !Plain(log))
                return false;
            using (var s = new FileStream(log, FileMode.Open, FileAccess.Read,
                                          FileShare.ReadWrite | FileShare.Delete))
            {
                s.Position = Math.Max(0, s.Length - 131072);
                using (var reader = new StreamReader(s)) return Denied93(reader.ReadToEnd(), file);
            }
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
    class Plan
    {
        public string Target, Args, Route, Block, Warning;
        public bool Package, Elevate;
        public string Explain()
        {
            return Block ?? (Route + (Warning == null ? "" : "  " + Warning));
        }
    }
    static bool Candidate(Package p)
    {
        return !p.IsFramework && !p.IsBundle && !p.IsResourcePackage;
    }
    static void Packages(List<Product> list, List<string> warnings)
    {
        try
        {
            foreach (var p in new PackageManager().FindPackagesForUser(""))
                try
                {
                    if (!Candidate(p))
                        continue;
                    var id = p.Id;
                    var v = id.Version;
                    string name = id.Name, pub = id.Publisher, loc = "";
                    try
                    {
                        if (!string.IsNullOrEmpty(p.DisplayName))
                            name = p.DisplayName;
                    }
                    catch (Exception)
                    {
                    }
                    try
                    {
                        if (!string.IsNullOrEmpty(p.PublisherDisplayName))
                            pub = p.PublisherDisplayName;
                    }
                    catch (Exception)
                    {
                    }
                    try
                    {
                        loc = p.InstalledLocation.Path;
                    }
                    catch (Exception)
                    {
                    }
                    list.Add(new Product {
                        Name = name, Publisher = pub,
                        Version = string.Format("{0}.{1}.{2}.{3}", v.Major, v.Minor, v.Build, v.Revision),
                        Location = loc, Installed = "", Id = id.FullName, Key = id.FullName,
                        Family = id.FamilyName, Protected = p.SignatureKind == PackageSignatureKind.System
                    });
                }
                catch (Exception ex)
                {
                    warnings.Add("Store entry: " + ex.Message);
                }
        }
        catch (Exception ex)
        {
            warnings.Add("Store inventory: " + ex.Message);
        }
    }
    internal static bool PackagePresent(Product p)
    {
        return new PackageManager().FindPackagesForUser("").Any(x => x.Id.FullName == p.Id);
    }
    static bool SplitCommand(string text, out string path, out string args)
    {
        path = args = "";
        if (string.IsNullOrWhiteSpace(text) || text.IndexOfAny(new[] { '\r', '\n', '\0' }) >= 0)
            return false;
        text = text.Trim();
        int end;
        if (text[0] == '"')
        {
            end = text.IndexOf('"', 1);
            if (end < 2)
                return false;
            path = text.Substring(1, end - 1);
            end++;
        }
        else
        {
            end = text.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (end < 1)
                return false;
            end += 4;
            path = text.Substring(0, end);
        }
        if (end < text.Length && !char.IsWhiteSpace(text[end]))
            return false;
        args = text.Substring(end).TrimStart();
        return Local(path) && Equal(Path.GetExtension(path), ".exe") && path.IndexOf('"') < 0;
    }
    static bool Edge(Product p, string file, string args)
    {
        return p.Hive == RegistryHive.LocalMachine && Equal(p.Name, "Microsoft Edge") &&
               Equal(p.Publisher, "Microsoft Corporation") &&
               new[] { Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.ProgramFiles }
                   .Any(dir =>
                        {
                            string root =
                                Path.Combine(Environment.GetFolderPath(dir), @"Microsoft\Edge\Application");
                            return Below(file, root) && Regex.IsMatch(file.Substring(root.Length),
                                                                      @"^\\[0-9.]+\\Installer\\setup\.exe$",
                                                                      RegexOptions.IgnoreCase);
                        }) &&
               Regex.IsMatch(args,
                             @"^--uninstall --msedge( --(channel=stable|system-level|verbose-logging))*$",
                             RegexOptions.IgnoreCase);
    }
    static bool MsiCode(string id)
    {
        Guid g;
        return Guid.TryParseExact(id, "B", out g);
    }
    static Plan Refuse(string reason)
    {
        return new Plan { Block = reason };
    }
    Plan Route(Product p)
    {
        if (p.Family != null)
        {
            if (p.Protected)
                return Refuse(
                    "Windows classifies this package as a system component. Veylisk leaves it installed.");
            return new Plan { Route = "Windows package removal for the current account", Package = true,
                              Target = p.Id, Warning = "Windows may also remove this account's app data." };
        }
        using (var k = p.Open())
        {
            if (k == null)
                return Refuse("Registration no longer exists. Refresh the application list.");
            if (!Equal(p.Name, Val(k, "DisplayName")) || !Equal(p.Publisher, Val(k, "Publisher")) ||
                !Equal(p.Version, Val(k, "DisplayVersion")) ||
                !Equal(p.Location, Val(k, "InstallLocation").Trim('"').TrimEnd('\\')))
                return Refuse("Registration changed. Refresh before uninstalling.");
            bool restricted = Val(k, "NoRemove") == "1";
            if (Val(k, "SystemComponent") == "1")
                return Refuse("This registration is marked as a system component. Use the parent " +
                              "product's installer.");
            if (p.MSI && MsiCode(p.Id) && Val(k, "WindowsInstaller") == "1")
            {
                if (restricted)
                    return Refuse("Windows Installer registration disables removal for this component.");
                return new Plan { Route = "Windows Installer",
                                  Target = Path.Combine(Environment.SystemDirectory, "msiexec.exe"),
                                  Args = "/x " + p.Id + " /qn /norestart",
                                  Elevate = !admin && p.Hive == RegistryHive.LocalMachine };
            }
            string command = Val(k, "UninstallString");
            bool quiet = command == "";
            if (quiet)
                command = Val(k, "QuietUninstallString");
            if (command == "")
                return Refuse("The publisher did not register an uninstall command. Repair or reinstall " +
                              "the app to restore its installer.");
            string file, args;
            if (!SplitCommand(command, out file, out args))
                return Refuse("No supported local executable in this uninstall command. Scripts and " +
                              "shell commands are excluded.");
            bool edge = Edge(p, file, args);
            if (restricted && edge && LastBlocked(file))
                return Refuse("Microsoft blocked this version of Edge from uninstalling (code 93, " +
                              "NoRemove=1). The installer skipped elevation. Retrying as administrator " +
                              "will not resolve this restriction.");
            if (restricted && !edge)
                return Refuse("The publisher disabled removal for this component (NoRemove).");
            if (!File.Exists(file))
                return Refuse("Registered uninstaller is missing: " + file);
            if (!Plain(file))
                return Refuse("The installer uses a link or nonlocal path.");
            var programRoots =
                new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) };
            bool machine = p.Hive == RegistryHive.LocalMachine;
            bool program = programRoots.Any(x => Below(file, x));
            bool cache = Below(file, Path.Combine(Environment.GetFolderPath(
                                                      Environment.SpecialFolder.CommonApplicationData),
                                                  "Package Cache"));
            bool personal = Below(file, local) || Below(file, roam);
            if (!program && !cache && !personal && !Below(file, p.Location))
                return Refuse(
                    "The uninstaller is outside the registered app and supported install folders.");
            if (Below(file, Environment.GetFolderPath(Environment.SpecialFolder.Windows)) ||
                Regex.IsMatch(
                    Path.GetFileName(file),
                    @"^(cmd|powershell|pwsh|wscript|cscript|rundll32|mshta|regsvr32|reg|msiexec|explorer|" +
                    @"python[0-9.]*|node|java|javaw|wmic|wsl|bash|conhost)\.exe$",
                    RegexOptions.IgnoreCase))
                return Refuse("This command uses a system host or interpreter instead of an application " +
                              "uninstaller.");
            if (admin && (!machine || !program))
                return Refuse(
                    "Run Veylisk normally without elevation to launch this user-level installer.");
            bool microsoft = machine && program && Equal(p.Publisher, "Microsoft Corporation");
            bool office =
                microsoft &&
                file.EndsWith(@"\Common Files\Microsoft Shared\ClickToRun\OfficeClickToRun.exe",
                              StringComparison.OrdinalIgnoreCase) &&
                Regex.IsMatch(args, @"(?:^|\s)productstoremove=[a-zA-Z0-9._-]+(?:$|\s)",
                              RegexOptions.IgnoreCase) &&
                Regex.IsMatch(args, @"(?:^|\s)scenariosubtype=ARP(?:$|\s)", RegexOptions.IgnoreCase);
            bool studio = microsoft &&
                          file.EndsWith(@"\Microsoft Visual Studio\Installer\setup.exe",
                                        StringComparison.OrdinalIgnoreCase) &&
                          args.StartsWith("uninstall --installPath ", StringComparison.OrdinalIgnoreCase);
            if (!office && !studio &&
                !Regex.IsMatch(Path.GetFileNameWithoutExtension(file), @"^(unins|uninst|remove|unwise)",
                               RegexOptions.IgnoreCase) &&
                !Regex.IsMatch(args, @"(^|\s)[-/]+(uninstall|remove|uninst|x)(\s|$|=)",
                               RegexOptions.IgnoreCase))
                return Refuse("The registered command could not be verified as an uninstall operation.");
            return new Plan {
                Route = edge     ? "Microsoft Edge installer"
                        : office ? "Microsoft Office Click-to-Run"
                        : studio ? "Visual Studio Installer"
                        : quiet  ? "Publisher's quiet uninstaller"
                                 : "Publisher's uninstaller",
                Target = file, Args = args,
                Warning = restricted
                              ? "Windows flags this Edge installation as non-removable (NoRemove=1). " +
                                "Microsoft's installer may refuse. No override will be used."
                              : null
            };
        }
    }
    static async Task<int> LaunchDirect(Plan plan)
    {
        if (plan.Package)
        {
            var mgr = new PackageManager();
            var item = mgr.FindPackagesForUser("").FirstOrDefault(x => x.Id.FullName == plan.Target);
            if (item == null || !Candidate(item) || item.SignatureKind == PackageSignatureKind.System)
                throw new InvalidOperationException("Package changed, missing or protected.");
            var op = mgr.RemovePackageAsync(plan.Target);
            while (op.Status == Windows.Foundation.AsyncStatus.Started)
                await Task.Delay(250);
            var result = op.GetResults();
            if (!string.IsNullOrEmpty(result.ErrorText))
                throw new IOException(result.ErrorText);
            if (result.ExtendedErrorCode != null)
                throw result.ExtendedErrorCode;
            return 0;
        }
        var info = new ProcessStartInfo(plan.Target, plan.Args) { UseShellExecute = plan.Elevate,
                                                                  WorkingDirectory =
                                                                      Path.GetDirectoryName(plan.Target) };
        if (plan.Elevate)
            info.Verb = "runas";
        Process started;
        try
        {
            started = Process.Start(info);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            if (ex.NativeErrorCode != 740 || plan.Elevate)
                throw;
            info.UseShellExecute = true;
            info.Verb = "runas";
            started = Process.Start(info);
        }
        using (var proc = started)
        {
            if (proc == null)
                throw new IOException("Windows did not return an installer process.");
            await Task.Run(() => proc.WaitForExit());
            return proc.ExitCode;
        }
    }
    static void AdminWindow()
    {
        Process.Start(new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,
                                           "--admin") { UseShellExecute = true, Verb = "runas" });
    }
    void UninstallApp(bool restore)
    {
        var p = current;
        var plan = Route(p);
        if (plan.Block != null)
        {
            status.Text = plan.Block;
            Brand.Prompt(p.Name, plan.Block);
            return;
        }
        if (!Yes("Uninstall " + p.Name + " " + p.Version + "?\nPublisher: " + p.Publisher + "\n\n" +
                 plan.Explain() + "\n\n" + plan.Target + "\n" + plan.Args +
                 ("\n\nSave your work and close the app. The installer controls what it removes. Veylisk " +
                  "will not delete additional files without confirmation.")))
            return;
        Run("Waiting for " + plan.Route + "…",
            async token =>
            {
                bool blocked = false;
                var before = Space();
                var errors = new List<string>();
                var stopped = new List<string>();
                if (restore)
                    await Task.Run(() => Restore(p.Name));
                if (!plan.Package && plan.Warning == null)
                    await Task.Run(() => CloseOwned(p, apps));
                try
                {
                    if (p.MSI && admin)
                        await Task.Run(() => StopOwned(p, apps, stopped));
                    var again = Route(p);
                    if (again.Block != null || again.Target != plan.Target || again.Args != plan.Args ||
                        again.Warning != plan.Warning || !p.Present())
                        throw new InvalidOperationException("Registration changed. Refresh and try again.");
                    int code = await Task.Run(() => LaunchDirect(again));
                    blocked = plan.Route == "Microsoft Edge installer" &&
                              (code == 93 || LastBlocked(plan.Target));
                    if (blocked)
                        errors.Add("Microsoft Edge installer blocked removal (code 93). Administrator " +
                                   "approval was not requested.");
                    else if (code == 3010 || code == 1641)
                        errors.Add("Windows reports a restart is required.");
                    else if (code != 0)
                        errors.Add(code == 1602 ? "Removal cancelled."
                                                : "Installer exit code " + code + ".");
                    status.Text = "Checking the installed app list…";
                    for (int j = 0; !blocked && j < 12 && p.Present(); j++)
                        await Task.Delay(500);
                }
                catch (Exception e)
                {
                    errors.Add(e.GetBaseException().Message);
                }
                finally
                {
                    if (stopped.Count != 0 && p.Present())
                        Restart(stopped);
                }
                var check = new List<string>();
                var live = await Task.Run(() => Products(check));
                errors.AddRange(check);
                bool found = p.Present() ||
                             live.Any(x => p.Family != null
                                               ? x.Family == p.Family
                                               : Equal(x.Name, p.Name) && Equal(x.Publisher, p.Publisher));
                if (found && !blocked)
                    errors.Add("The app is still registered. The installer may be unfinished, cancelled " +
                               "or blocked by Windows." +
                               (plan.Warning ?? ""));
                string verdict = found && blocked   ? "Removal blocked by Microsoft Edge (93)"
                                 : found            ? "Still installed"
                                 : check.Count != 0 ? "Removal not verified"
                                                    : "Registration removed";
                Report(p.Name + " — " + verdict, before, errors);
            },
            false);
    }
}
