using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Shapes;

partial class Cleaner
{
    class Dial : FrameworkElement
    {
        public double Used;
        protected override void OnRender(DrawingContext dc)
        {
            double r = Math.Min(ActualWidth, ActualHeight) / 2 - 4;
            var center = new Point(ActualWidth / 2, ActualHeight / 2);
            if (r < 15)
                return;
            dc.DrawEllipse(Color("Disc"), new Pen(Color("Line"), 1), center, r * .68, r * .68);
            for (int i = 0; i < 120; i++)
            {
                double a = (i * 3 - 90) * Math.PI / 180.0;
                double x = Math.Cos(a), y = Math.Sin(a);
                bool used = i < Math.Round(Used * 120);
                var pen = new Pen(used ? Color("Blue") : Color("Track"), r * .022);
                pen.StartLineCap = PenLineCap.Round;
                pen.EndLineCap = PenLineCap.Round;
                dc.DrawLine(pen, new Point(center.X + x * r * .755, center.Y + y * r * .755),
                            new Point(center.X + x * r * (i % 5 == 0 ? 1 : .94),
                                      center.Y + y * r * (i % 5 == 0 ? 1 : .94)));
            }
            double t = (Used * 360 - 90) * Math.PI / 180;
            dc.DrawEllipse(Color("Teal"), new Pen(Color("Panel"), 2),
                           new Point(center.X + Math.Cos(t) * r * .68, center.Y + Math.Sin(t) * r * .68), 4,
                           4);
        }
    }
    static TextBlock Txt(string text, double px, string color, bool bold = false)
    {
        return new TextBlock { Text = text,
                               FontFamily = new FontFamily("Helvetica Neue, OpenAI Sans, Arial"),
                               FontSize = px,
                               Foreground = Color(color),
                               FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                               VerticalAlignment = VerticalAlignment.Center,
                               TextTrimming = TextTrimming.CharacterEllipsis };
    }
    static FrameworkElement Symbol(string hex, string color, double size)
    {
        return new TextBlock {
            Text = char.ConvertFromUtf32(Convert.ToInt32(hex, 16)), FontSize = size,
            FontFamily = new FontFamily("Segoe MDL2 Assets"),       Foreground = Color(color),
            VerticalAlignment = VerticalAlignment.Center,           Margin = new Thickness(0, 0, 9, 0)
        };
    }
    void StyleTab(int j, bool active)
    {
        var b = (Button)nav.Children[j];
        string fg = active ? "Primary" : "Muted";
        b.Background = Color(active ? "Select" : "Panel");
        b.Padding = new Thickness(10, 10, 10, 10);
        b.Margin = new Thickness(0, 0, 4, 0);
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(Symbol(new[] { "E80F", "E71D", "EA99", "E768" }[j], fg, 15));
        sp.Children.Add(Txt(pages[j], 14, fg, true));
        b.Content = sp;
    }
    static DockPanel Detail(string key, string value, string shade)
    {
        var d = new DockPanel { Margin = new Thickness(0, 7, 0, 7) };
        var v = Txt(value, 16, "Ink", true);
        DockPanel.SetDock(v, Dock.Right);
        d.Children.Add(v);
        d.Children.Add(new Ellipse { Height = 9, Width = 9, Fill = Color(shade),
                                     Margin = new Thickness(0, 0, 10, 0) });
        d.Children.Add(Txt(key, 15, "Muted"));
        return d;
    }
    static Border Surface(UIElement child)
    {
        return new Border { Background = Color("Panel"), CornerRadius = new CornerRadius(12),
                            Padding = new Thickness(25, 22, 25, 20), Child = child };
    }
    static UIElement DriveView(string path, long free)
    {
        var drive = new DriveInfo(path);
        return DriveChart(path, free, drive.TotalSize, drive.VolumeLabel);
    }
    static UIElement DriveChart(string path, long free, long cap, string volumeLabel)
    {
        double used = cap == 0 ? 0 : 1.0 - free / (double)cap;
        var panel = new DockPanel();
        var top = new DockPanel();
        top.Children.Add(Symbol("EDA2", "Primary", 21));
        top.Children.Add(Txt((string.IsNullOrWhiteSpace(volumeLabel) ? "Local disk" : volumeLabel) + " (" +
                                 path.TrimEnd('\\') + ")",
                             20, "Ink", true));
        Top(panel, top);
        var bottom = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        bottom.Children.Add(Detail("Used", Size(cap - free), "Blue"));
        bottom.Children.Add(Detail("Available", Size(free), "Steel"));
        var line =
            new Border { Height = 1, Background = Color("Line"), Margin = new Thickness(0, 8, 0, 8) };
        bottom.Children.Add(line);
        bottom.Children.Add(Detail("Capacity", Size(cap), "Teal"));
        DockPanel.SetDock(bottom, Dock.Bottom);
        panel.Children.Add(bottom);
        var chart = new Grid { Margin = new Thickness(0, 12, 0, 3), MaxHeight = 310 };
        chart.Children.Add(new Dial { Used = used });
        var mid = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center,
                                   VerticalAlignment = VerticalAlignment.Center };
        var pct = Txt((used * 100).ToString("0.#") + "%", 36, "Ink", true);
        mid.Children.Add(pct);
        var desc = Txt("space used", 14, "Muted");
        desc.HorizontalAlignment = HorizontalAlignment.Center;
        mid.Children.Add(desc);
        chart.SizeChanged += (o, e) =>
        {
            pct.FontSize = Math.Max(19, Math.Min(39, chart.ActualHeight * .135));
            desc.FontSize = chart.ActualHeight < 200 ? 12 : 14;
        };
        chart.Children.Add(mid);
        panel.Children.Add(chart);
        return Surface(panel);
    }
    void Dashboard()
    {
        var d = Clear("Storage overview",
                      "Select an app to measure its files, or open Disk Cleaner to review temporary data.");
        var warns = new List<string>();
        apps = Products(warns);
        var spaces = Space();
        FillDashboard(d, warns, spaces, DriveView);
    }
    void FillDashboard(DockPanel d, List<string> warns, Dictionary<string, long> spaces,
                       Func<string, long, UIElement> drawDrive)
    {
        var outer = new Grid();
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(39, GridUnitType.Star) });
        outer.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(61, GridUnitType.Star) });
        var left = new Grid { Margin = new Thickness(0, 0, 18, 0) };
        outer.Children.Add(left);
        var tools = new WrapPanel();
        var clean = Btn("Open Disk Cleaner", () => Page(2), true);
        tools.Children.Add(clean);
        tools.Children.Add(Btn("Refresh", Dashboard));
        foreach (var kv in spaces)
        {
            var drive = kv;
            if (spaces.Count > 1)
                tools.Children.Add(Btn(drive.Key, () =>
                                                  {
                                                      left.Children.Clear();
                                                      left.Children.Add(drawDrive(drive.Key, drive.Value));
                                                  }));
        }
        Top(d, tools);
        if (spaces.Count > 0)
            left.Children.Add(drawDrive(spaces.First().Key, spaces.First().Value));
        else
            left.Children.Add(Label("No fixed drives available."));
        var right = new DockPanel();
        var head = new DockPanel();
        var all = Btn("All apps", () => Page(1));
        all.Margin = new Thickness(0);
        all.Padding = new Thickness(15, 7, 15, 7);
        DockPanel.SetDock(all, Dock.Right);
        head.Children.Add(all);
        head.Children.Add(Txt("Largest installations", 20, "Ink", true));
        Top(right, head);
        var sub = Txt("Estimated install sizes reported to Windows", 14, "Muted");
        sub.Margin = new Thickness(0, 4, 0, 15);
        Top(right, sub);
        var rank = new StackPanel();
        var largest =
            apps.Where(p => !p.Protected && p.MB > 0).OrderByDescending(p => p.MB).Take(6).ToList();
        string[] hues = { "Blue", "Teal", "Aqua", "Green", "Amber", "Coral", "Amber", "DeepTeal" };
        int index = 0;
        foreach (var item in largest)
        {
            var p = item;
            string hue = hues[index++];
            var row = new Grid();
            foreach (int len in new[] { 46, 0, 96, 24 })
                row.ColumnDefinitions.Add(
                    new ColumnDefinition { Width = len == 0 ? new GridLength(1, GridUnitType.Star)
                                                            : new GridLength(len) });
            var logo = new Border { Width = 34, Height = 34, HorizontalAlignment = HorizontalAlignment.Left,
                                    Background = Color(index % 2 == 0 ? "Mint" : "Select"),
                                    CornerRadius = new CornerRadius(10) };
            var initials = Txt(p.Name.Substring(0, 1).ToUpperInvariant(), 17,
                               index % 2 == 0 ? "DeepTeal" : "Strong", true);
            initials.HorizontalAlignment = HorizontalAlignment.Center;
            logo.Child = initials;
            row.Children.Add(logo);
            var center = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            center.Children.Add(Txt(p.Name, 14, "Ink", true));
            var meter = Meter(100.0 * p.MB / largest[0].MB);
            meter.Height = 5;
            meter.Margin = new Thickness(0, 8, 0, 1);
            meter.Foreground = Color(hue);
            center.Children.Add(meter);
            Grid.SetColumn(center, 1);
            row.Children.Add(center);
            var size = Txt(Size(p.MB * 1048576), 14, "Ink", true);
            size.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(size, 2);
            row.Children.Add(size);
            var arrow = Symbol("E76C", "Steel", 12);
            arrow.Margin = new Thickness(10, 0, 0, 0);
            Grid.SetColumn(arrow, 3);
            row.Children.Add(arrow);
            var link = Btn(p.Name, () =>
                                   {
                                       current = p;
                                       ScanApp();
                                   });
            link.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            link.Content = row;
            link.ToolTip = p.Name + "   " + p.Publisher;
            link.Background = Color("Panel");
            link.Padding = new Thickness(5, 10, 8, 10);
            link.Margin = new Thickness(0, 0, 3, 3);
            rank.Children.Add(link);
        }
        if (largest.Count == 0)
            rank.Children.Add(Label("No install sizes reported. Open All apps to inspect a program."));
        right.Children.Add(
            new ScrollViewer { Content = rank, VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                               HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled });
        var card = Surface(right);
        Grid.SetColumn(card, 1);
        outer.Children.Add(card);
        d.Children.Add(outer);
        status.Text = apps.Count + " registered applications    •    " + apps.Count(p => p.MB > 0) +
                      " with size estimates" +
                      (warns.Count == 0 ? "" : "    •    " + warns.Count + " read errors");
    }
    static void FitTable(DataGrid grid)
    {
        grid.MinColumnWidth = 60;
        grid.MaxColumnWidth = 2000;
        Action resize = () =>
        {
            if (grid.ActualWidth < 300)
                return;
            double[] fractions =
                grid.Columns.Count == 6 ? new[] { .31, .18, .13, .16, .13, .09 } : new[] { .25, .27, .48 };
            if (grid.Columns.Count != fractions.Length)
                return;
            for (int i = 0; i < fractions.Length; i++)
                grid.Columns[i].Width =
                    new DataGridLength(Math.Floor((grid.ActualWidth - 21) * fractions[i]));
        };
        grid.SizeChanged += (o, e) => resize();
        grid.AutoGeneratedColumns += (o, e) => resize();
        grid.AutoGeneratingColumn += (o, e) =>
        {
            string key = e.PropertyName;
            double width = key == "Name"        ? 2.4
                           : key == "Publisher" ? 1.55
                           : key == "Location"  ? 1.65
                           : key == "Command"   ? 4
                           : key == "Source"    ? 2
                                                : 1;
            e.Column.Width = (key == "Installed" || key == "MB")
                                 ? new DataGridLength(key == "Installed" ? 116 : 83)
                                 : new DataGridLength(width, DataGridLengthUnitType.Star);
            if (key == "MB")
                e.Column.Header = "MB";
            var col = e.Column as DataGridTextColumn;
            if (col == null)
                return;
            var style = new Style(typeof(TextBlock));
            style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis));
            style.Setters.Add(
                new Setter(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(key)));
            if (key == "Name")
                style.Setters.Add(new Setter(TextBlock.FontWeightProperty, FontWeights.SemiBold));
            if (key == "MB")
                style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty, TextAlignment.Right));
            col.ElementStyle = style;
        };
    }
    static void Breakdown(StackPanel view, Audit a, long total)
    {
        if (total <= 0)
            return;
        var groups = a.Items.Select(x => new { Title = x.Key, Bytes = x.Value.Sum(i => i.Size) })
                         .Where(x => x.Bytes > 0)
                         .OrderByDescending(x => x.Bytes)
                         .ToList();
        var strip = new Grid { Height = 11, Margin = new Thickness(3, 9, 3, 9) };
        var legend = new WrapPanel();
        string[] colors = { "Primary", "Teal", "Aqua", "DeepTeal", "Navy", "Steel" };
        int idx = 0;
        foreach (var g in groups.Take(6))
        {
            bool rest = idx == 5 && groups.Count > 6;
            long n = rest ? groups.Skip(5).Sum(x => x.Bytes) : g.Bytes;
            string name = rest ? "Other" : g.Title;
            string tooltip = name + "   " + Size(n) + "   (" + ((double)n / total).ToString("P1") + ")";
            strip.ColumnDefinitions.Add(
                new ColumnDefinition { Width = new GridLength(n / (double)total, GridUnitType.Star) });
            var block = new Border { CornerRadius = new CornerRadius(3), Background = Color(colors[idx]),
                                     Margin = new Thickness(0, 0, 2, 0), ToolTip = tooltip };
            Grid.SetColumn(block, idx);
            strip.Children.Add(block);
            var key = new StackPanel { Orientation = Orientation.Horizontal,
                                       Margin = new Thickness(3, 2, 20, 3) };
            key.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Color(colors[idx]),
                                           Margin = new Thickness(0, 0, 7, 0) });
            key.Children.Add(Txt(name + "   " + Size(n), 13, "Muted"));
            legend.Children.Add(key);
            idx++;
        }
        view.Children.Add(strip);
        view.Children.Add(legend);
    }
}
