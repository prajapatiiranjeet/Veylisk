using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
[assembly:AssemblyVersion("2.3.1.0")]
[assembly:AssemblyProduct("Veylisk")]
[assembly:AssemblyCompany("Ranjeet")]
[assembly:AssemblyDescription("Storage analysis and app removal. Made with Love by Ranjeet ♥")]
static class Brand
{
    public static BitmapImage Icon()
    {
        var b = new BitmapImage();
        using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("brand.png"))
        {
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.StreamSource = input;
            b.EndInit();
            b.Freeze();
        }
        return b;
    }
    static Brush Ink(string key, Brush fallback)
    {
        return Application.Current.TryFindResource(key) as Brush ?? fallback;
    }
    public static bool Prompt(string title, string message, string accept = null)
    {
        var a = Application.Current;
        if (!a.Dispatcher.CheckAccess())
            return a.Dispatcher.Invoke(() => Prompt(title, message, accept));
        var owner = a.MainWindow;
        bool owned = owner != null && owner.IsVisible;
        var window = new Window { Title = "Veylisk  |  " + title,
                                  Width = 510,
                                  SizeToContent = SizeToContent.Height,
                                  MaxHeight = SystemParameters.WorkArea.Height * .9,
                                  ResizeMode = ResizeMode.NoResize,
                                  ShowInTaskbar = !owned,
                                  WindowStartupLocation = owned ? WindowStartupLocation.CenterOwner
                                                                : WindowStartupLocation.CenterScreen,
                                  Background = Ink("Panel", Brushes.White),
                                  Foreground = Ink("Ink", Brushes.Black),
                                  Icon = Icon(),
                                  FontSize = 15 };
        if (owned)
        {
            window.Owner = owner;
            window.Resources.MergedDictionaries.Add(owner.Resources);
        }
        var area = new DockPanel { Margin = new Thickness(24), Background = window.Background };
        var row =
            new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 18) };
        row.Children.Add(new Image { Source = window.Icon, Width = 32, Height = 32 });
        row.Children.Add(new TextBlock { Text = "Veylisk", Margin = new Thickness(10, 0, 0, 0),
                                         VerticalAlignment = VerticalAlignment.Center, FontSize = 22,
                                         FontWeight = FontWeights.Bold });
        DockPanel.SetDock(row, Dock.Top);
        area.Children.Add(row);
        var footer = new StackPanel { Orientation = Orientation.Horizontal,
                                      HorizontalAlignment = HorizontalAlignment.Right,
                                      Margin = new Thickness(0, 15, 0, 0) };
        footer.Children.Add(new TextBlock { Text = "Made with Love by ", FontSize = 13,
                                            Foreground = Ink("Muted", Brushes.DimGray) });
        footer.Children.Add(
            new TextBlock { Text = "Ranjeet", FontSize = 13, FontWeight = FontWeights.Bold });
        footer.Children.Add(new TextBlock { Text = "  ♥", FontSize = 14, Foreground = Brushes.Crimson });
        DockPanel.SetDock(footer, Dock.Bottom);
        area.Children.Add(footer);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal,
                                       HorizontalAlignment = HorizontalAlignment.Right,
                                       Margin = new Thickness(0, 0, 12, 0) };
        var cancel = new Button { Content = accept == null ? "Close" : "Cancel",
                                  Padding = new Thickness(15, 8, 15, 8), Margin = new Thickness(0),
                                  IsDefault = true, IsCancel = true };
        cancel.Click += (o, e) => window.DialogResult = false;
        buttons.Children.Add(cancel);
        if (accept != null)
        {
            var ok = new Button { Content = accept, Tag = "primary", Padding = new Thickness(15, 8, 15, 8),
                                  Margin = new Thickness(10, 0, 0, 0) };
            ok.Click += (o, e) => window.DialogResult = true;
            buttons.Children.Add(ok);
        }
        DockPanel.SetDock(buttons, Dock.Bottom);
        area.Children.Add(buttons);
        var content = new StackPanel();
        content.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, FontSize = 18,
                                             TextWrapping = TextWrapping.Wrap });
        content.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap,
                                             Margin = new Thickness(0, 10, 0, 20) });
        area.Children.Add(new ScrollViewer { Content = content,
                                             VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                                             MaxHeight = SystemParameters.WorkArea.Height * .55 });
        window.Content = area;
        window.ContentRendered += (o, e) => cancel.Focus();
        return window.ShowDialog() == true;
    }
}
