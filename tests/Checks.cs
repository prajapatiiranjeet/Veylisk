using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
partial class Cleaner
{
    public static int RunChecks()
    {
        try
        {
            var app = new Application();
            string sample = "[7:1] Command Line: setup.exe --uninstall --msedge --system-level\n[7:1] " +
                            "Uninstall was blocked for this product: 93.";
            if (!Denied93(sample, "setup.exe") || Denied93(sample, "other.exe") ||
                Denied93(sample.Replace("[7:1] Uninstall", "[3:1] Uninstall"), "setup.exe") ||
                Denied93(sample + "\n[8:2] Command Line: setup.exe --uninstall --msedge --system-level",
                         "setup.exe"))
                return 5;
            string f, a1;
            if (!SplitCommand(@"""C:\Program Files\Acme\uninstall.exe"" /remove", out f, out a1) ||
                a1 != "/remove" || SplitCommand("cmd.exe /x", out f, out a1) ||
                SplitCommand(@"\\server\app\uninstall.exe", out f, out a1) ||
                SplitCommand(@"C:\App\uninstall.exe.foo", out f, out a1))
                return 2;
            string exe = Path.Combine(Environment.CurrentDirectory, "UninstallFixture.exe");
            if (!SplitCommand("\"" + exe + "\" --uninstall", out f, out a1))
                return 3;
            var code = LaunchDirect(new Plan { Target = f, Args = a1 }).GetAwaiter().GetResult();
            Console.WriteLine("Fixture exit code " + code);
            return code == 42 ? 0 : 4;
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            return 1;
        }
    }
}

class Checks
{
    [STAThread]
    public static int Main()
    {
        return Cleaner.RunChecks();
    }
}
