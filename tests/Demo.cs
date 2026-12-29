using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.IO;
using System.Collections.Generic;
partial class Cleaner
{
    public void RenderExample()
    {
        apps = new List<Product>();
        var names = new[] { "Horizon Studio", "Northwind Maps", "Prism Audio",
                            "Lumen Editor",   "Atlas Notes",    "Pebble Mail" };
        var sizes = new long[] { 4210, 3219, 2180, 1570, 807, 453 };
        for (int i = 0; i < names.Length; i++)
            apps.Add(new Product { Name = names[i], MB = sizes[i] });
        var page =
            Clear("Storage overview",
                  "Select an app to measure its files, or open Disk Cleaner to review temporary data.");
        FillDashboard(page, new List<string>(), new Dictionary<string, long> { { @"C:\", 312L << 30 } },
                      (path, free) => DriveChart(path, free, 512L << 30, "Local disk"));
        Find<TextBlock>("Role").Text = "Standard access";
        var root = (FrameworkElement)w.Content;
        foreach (bool night in new[] { false, true })
        {
            ApplyTheme(night);
            root.Measure(new Size(1250, 780));
            root.Arrange(new Rect(0, 0, 1250, 780));
            root.UpdateLayout();
            var img = new RenderTargetBitmap(1250, 780, 96, 96, PixelFormats.Pbgra32);
            img.Render(root);
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(img));
            using (var f = File.Create(night ? "docs/dashboard-dark.png" : "docs/dashboard-light.png"))
                encoder.Save(f);
        }
    }
}
class Demo
{
    [STAThread]
    static void Main()
    {
        var app = new Application();
        new Cleaner().RenderExample();
    }
}
