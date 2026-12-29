using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Security.Principal;
using System.Management;
using Microsoft.Win32;
using System.Runtime.InteropServices;
[assembly:AssemblyTitle("Veylisk")]
partial class Cleaner
{
    Window w;
    StackPanel nav;
    Grid body;
    TextBlock status;
    Button stop;
    CancellationTokenSource cancel;
    List<Product> apps = new List<Product>();
    Product current;
    Audit audit;
    bool busy;
    bool admin =
        new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator);
    string[] pages = { "Dashboard", "Uninstaller", "Disk Cleaner", "Startup Manager" };

    T Find<T>(string name)
        where T : class
    {
        return (T)w.FindName(name);
    }
    static TextBlock Label(string s, double size = 14, string c = "Black")
    {
        return new TextBlock { Text = s,
                               FontSize = size >= 18 ? 21 : size + 1,
                               FontWeight = size >= 18 ? FontWeights.SemiBold : FontWeights.Normal,
                               Foreground = Color(c == "Black" ? "Ink" : c),
                               Margin = new Thickness(3, 6, 3, 8),
                               TextWrapping = TextWrapping.Wrap };
    }
    static Button Btn(string s, Action a, bool primary = false)
    {
        var b = new Button { Content = s };
        if (primary)
            b.Tag = "primary";
        b.Click += (o, e) =>
        {
            try
            {
                a();
            }
            catch (Exception ex)
            {
                Brand.Prompt("Operation stopped", ex.Message);
            }
        };
        return b;
    }
    static void Top(DockPanel d, UIElement e)
    {
        DockPanel.SetDock(e, Dock.Top);
        d.Children.Add(e);
    }
    static bool Yes(string s)
    {
        return Brand.Prompt("Confirm action", s, "Continue");
    }
    static void Settings(string s)
    {
        Process.Start(new ProcessStartInfo(s) { UseShellExecute = true });
    }
    internal Cleaner()
    {
        ApplyTheme(Preference());
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml")) w =
            (Window)XamlReader.Load(stream);
        nav = Find<StackPanel>("Nav");
        body = Find<Grid>("Body");
        status = Find<TextBlock>("Status");
        stop = Find<Button>("Stop");
        stop.Click += (o, e) =>
        {
            if (cancel != null)
                cancel.Cancel();
        };
        w.Icon = Brand.Icon();
        SetupTheme();
        Find<TextBlock>("Role").Text = (admin ? "Administrator" : "Standard access");
        for (int i = 0; i < 4; i++)
        {
            int j = i;
            nav.Children.Add(Btn(pages[i], () => Page(j)));
        }
        w.Closing += (o, e) =>
        {
            if (busy)
            {
                e.Cancel = true;
                if (cancel != null)
                    cancel.Cancel();
                status.Text = "Please wait for the operation to finish.";
            }
        };
        Page(0);
    }
    async void Run(string title, Func<CancellationToken, Task> work, bool interrupt = true)
    {
        if (busy)
            return;
        busy = true;
        nav.IsEnabled = body.IsEnabled = false;
        status.Text = title;
        cancel = interrupt ? new CancellationTokenSource() : null;
        stop.Visibility = interrupt ? Visibility.Visible : Visibility.Collapsed;
        try
        {
            await work(cancel == null ? CancellationToken.None : cancel.Token);
        }
        catch (OperationCanceledException)
        {
            status.Text = "Cancelled.";
        }
        catch (Exception ex)
        {
            status.Text = ex.GetBaseException().Message;
            Brand.Prompt("Operation stopped", status.Text);
        }
        finally
        {
            if (cancel != null)
                cancel.Dispose();
            cancel = null;
            busy = false;
            nav.IsEnabled = body.IsEnabled = true;
            stop.Visibility = Visibility.Collapsed;
        }
    }
    DockPanel Clear(string title, string hint)
    {
        body.Children.Clear();
        var d = new DockPanel();
        body.Children.Add(d);
        Find<TextBlock>("TitleText").Text = title;
        Find<TextBlock>("Hint").Text = hint;
        status.Text = "Ready";
        return d;
    }
    void Page(int i)
    {
        for (int j = 0; j < 4; j++)
            StyleTab(j, i == j);
        if (i == 0)
            Dashboard();
        if (i == 1)
            Inventory();
        if (i == 2)
            CleanPage();
        if (i == 3)
            StartPage();
    }
    static Dictionary<string, long> Space()
    {
        var s = new Dictionary<string, long>();
        foreach (var d in DriveInfo.GetDrives())
            try
            {
                if (d.DriveType == DriveType.Fixed && d.IsReady)
                    s[d.Name] = d.TotalFreeSpace;
            }
            catch (IOException)
            {
            }
        return s;
    }
    static Border Card(UIElement x)
    {
        return new Border { Child = x,
                            Padding = new Thickness(19),
                            Background = Color("Panel"),
                            CornerRadius = new CornerRadius(12),
                            BorderBrush = Color("Line"),
                            BorderThickness = new Thickness(1),
                            Margin = new Thickness(0, 0, 10, 12) };
    }
    static ProgressBar Meter(double value)
    {
        return new ProgressBar { Minimum = 0,
                                 Maximum = 100,
                                 Value = Math.Min(100, Math.Max(0, value)),
                                 Height = 10,
                                 Background = Color("Panel"),
                                 Foreground = Color("Primary"),
                                 BorderBrush = Color("Line"),
                                 BorderThickness = new Thickness(1),
                                 Margin = new Thickness(3, 6, 3, 10) };
    }
    static StackPanel Drives(Dictionary<string, long> before = null)
    {
        var panel = new StackPanel();
        foreach (var pair in Space())
        {
            var drive = new DriveInfo(pair.Key);
            long cap = drive.TotalSize;
            if (cap == 0)
                continue;
            var box = new StackPanel();
            box.Children.Add(Label(pair.Key + "   " + drive.VolumeLabel + "      " + Size(pair.Value) +
                                       " free of " + Size(cap),
                                   19));
            if (before != null && before.ContainsKey(pair.Key))
            {
                box.Children.Add(Label("Before   " + Size(cap - before[pair.Key]) + " used"));
                box.Children.Add(Meter(100.0 * (cap - before[pair.Key]) / cap));
            }
            box.Children.Add(Label((before == null ? "Used" : "After") + "    " + Size(cap - pair.Value) +
                                       "    •    " + (1.0 - pair.Value / (double)cap).ToString("P1"),
                                   14, "Black"));
            box.Children.Add(Meter(100.0 * (cap - pair.Value) / cap));
            panel.Children.Add(Card(box));
        }
        return panel;
    }
    static DataGrid Table()
    {
        return new DataGrid { IsReadOnly = true,
                              AutoGenerateColumns = true,
                              CanUserAddRows = false,
                              SelectionMode = DataGridSelectionMode.Single,
                              Background = Color("Panel"),
                              Foreground = Color("Ink"),
                              RowBackground = Color("Panel"),
                              AlternatingRowBackground = Color("Panel"),
                              RowHeight = 45,
                              GridLinesVisibility = DataGridGridLinesVisibility.None,
                              HeadersVisibility = DataGridHeadersVisibility.Column,
                              BorderBrush = Color("Line"),
                              BorderThickness = new Thickness(1),
                              MinColumnWidth = 90,
                              MaxColumnWidth = 420 };
    }
    void Inventory()
    {
        var d = Clear("Uninstaller", "Select an app to uninstall directly, or double-click to inspect " +
                                     "files and review removal options.");
        var warnings = new List<string>();
        apps = Products(warnings);
        var t = Table();
        FitTable(t);
        var search = new TextBox { Width = 252,
                                   Height = 42,
                                   Padding = new Thickness(9),
                                   Background = Color("Panel"),
                                   Foreground = Color("Ink"),
                                   BorderBrush = Color("Line"),
                                   BorderThickness = new Thickness(1),
                                   Margin = new Thickness(0, 0, 10, 8) };
        var bar = new WrapPanel();
        var hidden =
            new CheckBox { Content = "Show components", VerticalAlignment = VerticalAlignment.Center };
        bar.Children.Add(search);
        Action inspect = () =>
        {
            var p = t.SelectedItem as Product;
            if (p == null)
            {
                status.Text = "Select an app first.";
                return;
            }
            current = p;
            ScanApp();
        };
        bar.Children.Add(Btn("Inspect selected", inspect, true));
        bar.Children.Add(Btn("Refresh", Inventory));
        bar.Children.Add(Btn("Uninstall…", () =>
                                           {
                                               var p = t.SelectedItem as Product;
                                               if (p == null)
                                               {
                                                   status.Text = "Select an app first.";
                                                   return;
                                               }
                                               current = p;
                                               UninstallApp(false);
                                           }));
        if (!admin)
            bar.Children.Add(Btn("Admin window", AdminWindow));
        bar.Children.Add(hidden);
        Top(d, bar);
        Action filter = () =>
        {
            var shown =
                apps.Where(p => (hidden.IsChecked == true || !p.Protected) &&
                                (p.Name + " " + p.Publisher + " " + p.Family)
                                        .IndexOf(search.Text, StringComparison.OrdinalIgnoreCase) >= 0)
                    .ToList();
            t.ItemsSource = shown;
            status.Text =
                shown.Count + " of " + apps.Count + " shown. Select an app to check its removal method." +
                (warnings.Count > 0 ? " Read warnings: " + string.Join(" / ", warnings.Take(2)) : "");
        };
        search.TextChanged += (o, e) => filter();
        hidden.Click += (o, e) => filter();
        filter();
        t.SelectionChanged += (o, e) =>
        {
            Product p = t.SelectedItem as Product;
            if (p == null)
                return;
            try
            {
                status.Text = p.Name + "   /   " + Route(p).Explain();
            }
            catch (Exception ex)
            {
                status.Text = ex.Message;
            }
        };
        t.MouseDoubleClick += (o, e) =>
        {
            if (t.SelectedItem != null && !busy)
                inspect();
        };
        d.Children.Add(t);
    }
    void ScanApp()
    {
        Run("Scanning " + current.Name + "…", async token =>
                                              {
                                                  var result =
                                                      await Task.Run(() => Inspect(current, apps, token));
                                                  token.ThrowIfCancellationRequested();
                                                  audit = result;
                                                  Review(false);
                                              });
    }
    void CleanPage()
    {
        var d = Clear("Disk Cleaner", "Review temp files and Chrome, Edge and Firefox caches. Windows " +
                                      "manages the update and thumbnail caches.");
        var bar = new WrapPanel();
        bar.Children.Add(Btn("Scan for files",
                             () => Run("Measuring disk cleanup candidates…",
                                       async token =>
                                       {
                                           audit = await Task.Run(() => Junk(token));
                                           token.ThrowIfCancellationRequested();
                                           Review(true);
                                       }),
                             true));
        bar.Children.Add(Btn("Windows temporary files", () => Settings("ms-settings:storagesense")));
        bar.Children.Add(Btn("Recycle Bin", () => Settings("shell:RecycleBinFolder")));
        bar.Children.Add(Btn("Empty Recycle Bin", EmptyBin));
        Top(d, bar);
        d.Children.Add(new ScrollViewer { Content = Drives(),
                                          VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
    }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    static extern int SHEmptyRecycleBin(IntPtr owner, string root, uint flags);
    void EmptyBin()
    {
        if (!Yes("Permanently empty your Recycle Bin on all drives?"))
            return;
        var before = Space();
        int hr = SHEmptyRecycleBin(new System.Windows.Interop.WindowInteropHelper(w).Handle, null, 0);
        if (hr != 0)
        {
            status.Text = "Recycle Bin operation cancelled or failed (" + hr + ").";
            return;
        }
        Report("Recycle Bin emptied.", before, new List<string>());
    }
    void StartPage()
    {
        var d = Clear("Startup Manager", "Registry Run and RunOnce entries. Open Windows Startup Apps to " +
                                         "enable or disable supported entries.");
        var warns = new List<string>();
        var t = Table();
        FitTable(t);
        var rows = Startup(warns);
        t.ItemsSource = rows;
        var bar = new WrapPanel();
        bar.Children.Add(Btn("Manage startup apps", () => Settings("ms-settings:startupapps"), true));
        bar.Children.Add(Btn("Refresh", StartPage));
        Top(d, bar);
        d.Children.Add(t);
        status.Text = rows.Count + " entries    •    " + warns.Count + " read errors";
    }
    void Review(bool junk)
    {
        for (int j = 0; j < 4; j++)
            StyleTab(j, j == (junk ? 2 : 1));
        var d = Clear(junk ? "Cleanup review" : current.Name,
                      junk ? "Close your browsers first. Only eligible files will be deleted."
                           : "Path matches are candidates. Documents, application binaries and system " +
                             "integrations are review-only.");
        var selected = new HashSet<Sample>();
        var bar = new WrapPanel();
        var restore = new CheckBox { Content = "Restore point" };
        bar.Children.Add(Btn(junk ? "Back" : "All apps", () => Page(junk ? 2 : 1)));
        if (!junk)
        {
            bar.Children.Add(Btn("Uninstall…", () => UninstallApp(restore.IsChecked == true), true));
            bar.Children.Add(Btn("Rescan", ScanApp));
            if (admin)
                bar.Children.Add(restore);
            else
                bar.Children.Add(Btn("Admin window", AdminWindow));
            if (audit.Starts.Count > 0)
                bar.Children.Add(Btn("Orphaned startup…", Orphans));
            if (audit.Items.ContainsKey("Software keys"))
                bar.Children.Add(Btn("Empty keys…", EmptyKeys));
        }
        bar.Children.Add(
            Btn(junk ? "Delete checked…" : "Clean leftovers…", () => Remove(selected, junk), junk));
        Top(d, bar);
        if (!junk)
        {
            try
            {
                Top(d, Label(Route(current).Explain(), 14));
            }
            catch (Exception e)
            {
                Top(d, Label(e.Message));
            }
        }
        var all = audit.Items.Values.SelectMany(x => x).Where(x => x.Root != null).ToList();
        long sum = all.Sum(x => x.Size);
        var summary = new StackPanel();
        summary.Children.Add(Label(Size(sum) + " measured    •    " + all.Count.ToString("N0") +
                                       (all.Count == 1 ? " file" : " files") + "    •    " +
                                       Size(all.Where(x => x.Can).Sum(x => x.Size)) + " eligible",
                                   18, "Black"));
        Breakdown(summary, audit, sum);
        Top(d, Card(summary));
        var tree = new TreeView { Background = Color("Panel"), BorderBrush = Color("Line"),
                                  BorderThickness = new Thickness(1), Padding = new Thickness(9) };
        Action update = () => status.Text =
            selected.Count + " selected    •    " + Size(selected.Sum(x => x.Size)) + "    •    " +
            audit.Warn.Count + " scan warnings. Expand a category to review paths.";
        foreach (var pair in audit.Items.OrderByDescending(x => x.Value.Sum(f => f.Size)))
        {
            var entries = pair.Value;
            var allowed = entries.Where(x => x.Can).ToList();
            var label = pair.Key + "    /    " + entries.Count.ToString("N0") +
                        (entries.Count == 1 ? " item" : " items") + "    /    " +
                        Size(entries.Sum(x => x.Size)) + "    /    " +
                        (allowed.Count == 0 ? "Review only" : allowed.Count + " eligible");
            var check = new CheckBox { Content = label, IsEnabled = allowed.Count > 0 };
            var node = new TreeViewItem { Header = allowed.Count == 0 ? (object)Label(label) : check };
            tree.Items.Add(node);
            var boxes = new Dictionary<Sample, CheckBox>();
            bool syncing = false;
            check.Click += (o, e) =>
            {
                syncing = true;
                foreach (var f in allowed)
                {
                    if (check.IsChecked == true)
                        selected.Add(f);
                    else
                        selected.Remove(f);
                    if (boxes.ContainsKey(f))
                        boxes[f].IsChecked = check.IsChecked;
                }
                syncing = false;
                update();
            };
            int index = 0;
            Action more = null;
            more = () =>
            {
                int end = Math.Min(index + 100, entries.Count);
                for (; index < end; index++)
                {
                    var f = entries[index];
                    string text = (f.Root == null ? "" : Size(f.Size) + "    ") + f.Path;
                    if (!f.Can)
                    {
                        node.Items.Add(Label(text, 13));
                        continue;
                    }
                    var cb = new CheckBox { Content = text, IsChecked = selected.Contains(f) };
                    boxes[f] = cb;
                    cb.Click += (o, e) =>
                    {
                        if (syncing)
                            return;
                        if (cb.IsChecked == true)
                            selected.Add(f);
                        else
                            selected.Remove(f);
                        check.IsChecked = allowed.All(selected.Contains);
                        update();
                    };
                    node.Items.Add(cb);
                }
                if (index < entries.Count)
                {
                    Button next = null;
                    next = Btn("Show next 100", () =>
                                                {
                                                    node.Items.Remove(next);
                                                    more();
                                                });
                    node.Items.Add(next);
                }
            };
            node.Items.Add("Loading…");
            node.Expanded += (o, e) =>
            {
                if (index == 0)
                {
                    node.Items.Clear();
                    more();
                }
            };
        }
        if (audit.Warn.Count > 0)
        {
            var warn = new TreeViewItem { Header = Label("Warnings • " + audit.Warn.Count, 14, "Black") };
            foreach (string msg in audit.Warn.Take(100))
                warn.Items.Add(Label(msg));
            tree.Items.Add(warn);
        }
        d.Children.Add(tree);
        update();
    }
    void Remove(HashSet<Sample> selection, bool junk)
    {
        if (selection.Count == 0)
        {
            status.Text = "Check eligible files first.";
            return;
        }
        if (!junk && current.Present())
        {
            status.Text = "Uninstall the app first, then rescan for remaining files.";
            return;
        }
        if (!Yes("Permanently delete " + selection.Count + " checked files (" +
                 Size(selection.Sum(x => x.Size)) + ")?\nThis bypasses the Recycle Bin.\n\n" +
                 string.Join("\n", selection.Take(5).Select(x => x.Path))))
            return;
        Run("Validating and removing checked files…",
            async token =>
            {
                var before = Space();
                var errors = new List<string>();
                int count = 0;
                long bytes = 0;
                await Task.Run(() =>
                               {
                                   if (!junk)
                                   {
                                       var now = Products(errors);
                                       if (errors.Count > 0 || now.Any(x => Equal(x.Name, current.Name) ||
                                                                            Equal(x.Key, current.Key)))
                                           throw new IOException(
                                               "Unable to verify removal or another installation exists.");
                                   }
                                   foreach (var s in selection)
                                   {
                                       if (token.IsCancellationRequested)
                                           break;
                                       try
                                       {
                                           DeleteChecked(s);
                                           count++;
                                           bytes += s.Size;
                                       }
                                       catch (Exception ex)
                                       {
                                           errors.Add(s.Path + "  " + ex.Message);
                                       }
                                   }
                               });
                Report(count + " of " + selection.Count + " files deleted   •   " + Size(bytes) +
                           " logical size   •   0 registry keys removed",
                       before, errors);
            });
    }
    void Report(string text, Dictionary<string, long> before, List<string> errors)
    {
        var d = Clear("Operation report", text);
        var bar = new WrapPanel();
        bar.Children.Add(Btn("Dashboard", () => Page(0)));
        bar.Children.Add(Btn("Applications", () => Page(1)));
        if (current != null)
            bar.Children.Add(Btn("Rescan " + current.Name, () =>
                                                           { ScanApp(); }));
        Top(d, bar);
        var panel = Drives(before);
        foreach (var error in errors.Take(100))
            panel.Children.Add(Label(error, 13, "Black"));
        d.Children.Add(new ScrollViewer { Content = panel });
        status.Text = errors.Count + (" issues   •   Free space changes include other disk activity. " +
                                      "Review-only items are retained.");
    }
    static void Restore(string name)
    {
        using (var sr = new ManagementClass(@"\\.\root\default:SystemRestore"))
        {
            var result =
                sr.InvokeMethod("CreateRestorePoint", new object[] { "Before removing " + name, 0u, 100u });
            if (result == null || Convert.ToUInt32(result) != 0)
                throw new IOException("Restore point request failed. Uninstall cancelled.");
        }
    }
    [STAThread]
    static int Main(string[] args)
    {
        bool test = args.Contains("--test");
        try
        {
            var app = new Application();
            var c = new Cleaner();
            if (test)
            {
                c.Tests();
                return 0;
            }
            return app.Run(c.w);
        }
        catch (Exception e)
        {
            if (test)
                File.WriteAllText("test-error.txt", e.ToString());
            else
                Brand.Prompt("Startup error", e.Message);
            return 1;
        }
    }
    void Tests()
    {
        Page(1);
        var table = ((DockPanel)body.Children[0]).Children.OfType<DataGrid>().Single();
        if (table.Items.Count > 0)
        {
            table.SelectedIndex = 0;
            object prior = table.SelectedItem;
            ApplyTheme(true);
            ApplyTheme(false);
            if (prior == null || table.SelectedItem != prior)
                throw new Exception("Theme lost app selection");
        }
        for (int j = 0; j < 4; j++)
        {
            Page(j);
            w.Measure(new Size(1240, 780));
            w.Arrange(new Rect(0, 0, 1240, 780));
            w.UpdateLayout();
        }
        if (SafeName("..") || SafeName("Windows") || !SafeName("Example App") ||
            Below(@"C:\Apps\Test2\x", @"C:\Apps\Test"))
            throw new Exception("Path tests");
        string root = Path.Combine(Environment.CurrentDirectory, "test-" + Guid.NewGuid().ToString("N"));
        home = root;
        local = Path.Combine(root, @"AppData\Local");
        roam = Path.Combine(root, @"AppData\Roaming");
        string folder = Path.Combine(local, @"Example App\Cache");
        Directory.CreateDirectory(folder);
        foreach (string s in new[] { "one.tmp", "two.tmp", "keep.dll" })
            File.WriteAllText(Path.Combine(folder, s), "test");
        File.WriteAllText(Path.Combine(local, @"Example App\settings.json"), "config");
        audit = new Audit();
        ScanDir(audit, "Local", Path.Combine(local, "Example App"), true, false, true);
        var files = audit.Items.Values.SelectMany(x => x).Where(x => x.Can).ToList();
        if (files.Count != 2 || audit.Seen.Count != 4)
            throw new Exception("Eligibility");
        current = new Product { Name = "Example App", Location = @"C:\Apps\Test" };
        Review(false);
        w.UpdateLayout();
        var tv = ((DockPanel)body.Children[0]).Children.OfType<TreeView>().Single();
        var cb = tv.Items.Cast<TreeViewItem>().Select(x => x.Header).OfType<CheckBox>().First();
        cb.IsChecked = true;
        cb.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var msg = status.Text;
        ApplyTheme(true);
        w.UpdateLayout();
        ApplyTheme(false);
        w.UpdateLayout();
        if (cb.IsChecked != true || status.Text != msg || !msg.StartsWith("2 selected"))
            throw new Exception("Theme lost cleanup selection");
        if (!Related(@"""C:\Apps\Test\app.exe"" --start", current) ||
            Related(@"C:\Apps\Test2\app.exe", current))
            throw new Exception("Ownership");
        File.AppendAllText(files[0].Path, "changed");
        try
        {
            DeleteChecked(files[0]);
            throw new Exception("Changed file deleted");
        }
        catch (IOException)
        {
        }
        DeleteChecked(files[1]);
        if (File.Exists(files[1].Path) || !File.Exists(files[0].Path))
            throw new Exception("Delete verification");
        current.Key = Uninstall + "\\" + Guid.NewGuid().ToString();
        current.Hive = RegistryHive.CurrentUser;
        current.View = RegistryView.Registry64;
        current.Location = "";
        var full = Inspect(current, new List<Product> { current }, CancellationToken.None);
        if (full.Seen.Count != 3 || !full.Items.ContainsKey("Registration"))
            throw new Exception("Inspection failed");
        var cts = new CancellationTokenSource();
        cts.Cancel();
        try
        {
            Inspect(current, new List<Product> { current }, cts.Token);
            throw new Exception("Failed cancellation");
        }
        catch (OperationCanceledException)
        {
        }
        Report("Test", Space(), new List<string>());
        w.UpdateLayout();
        File.WriteAllText(
            "test-result.txt",
            "PASS: theme switching with app and cleanup selections, navigation, registry inventory, path " +
            "boundaries, file eligibility, changed file refusal, handle deletion, synthetic app " +
            "inspection with absent registration, cancellation and report construction.");
    }
}
