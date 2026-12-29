using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using Microsoft.Win32;

partial class Cleaner
{
    const string PrefKey = @"Software\Veylisk\Appearance";
    static readonly string[][] Palette = {
        new[] { "Canvas", "#F6F6F6", "#101010" },      new[] { "Panel", "#FFFFFF", "#1B1B1B" },
        new[] { "Ink", "#101010", "#FAFAFA" },         new[] { "Muted", "#555555", "#BDBDBD" },
        new[] { "Line", "#DDDDDD", "#363636" },        new[] { "Soft", "#EEEEEE", "#303030" },
        new[] { "Hover", "#E6E6E6", "#383838" },       new[] { "Select", "#DCEBFF", "#18345E" },
        new[] { "Over", "#F1F5FC", "#25374D" },        new[] { "Primary", "#105DC8", "#81B6FF" },
        new[] { "Strong", "#00264F", "#D0EDFA" },      new[] { "Blue", "#3D8DFF", "#3D8DFF" },
        new[] { "Teal", "#0097A7", "#47E2C2" },        new[] { "Aqua", "#419DC5", "#6DCBF4" },
        new[] { "Green", "#438732", "#85DF7B" },       new[] { "Coral", "#E25C60", "#F67576" },
        new[] { "Amber", "#C08A14", "#F7CB59" },       new[] { "Steel", "#696969", "#B3B3B3" },
        new[] { "Border", "#858585", "#878787" },      new[] { "Track", "#D1D2D3", "#494949" },
        new[] { "Disc", "#FCFCFC", "#151515" },        new[] { "Mint", "#DDF5F1", "#133B35" },
        new[] { "DeepTeal", "#00665F", "#75EACF" },    new[] { "Navy", "#00264F", "#D0EDFA" },
        new[] { "Caret", "#000000", "#FFFFFF" },       new[] { "Action", "#101010", "#FFFFFF" },
        new[] { "ActionHover", "#343434", "#DDDDDD" }, new[] { "ActionText", "#FFFFFF", "#101010" },
    };
    static Dictionary<string, SolidColorBrush> paints = new Dictionary<string, SolidColorBrush>();
    bool dark;
    static Brush Color(string key)
    {
        return paints[key];
    }
    static bool Preference()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(PrefKey) ??
                             Registry.CurrentUser.OpenSubKey(
                                 @"Software\DiskCleaner\Appearance")) if (key != null) return Convert
                    .ToString(key.GetValue("Mode")) == "Dark";
        }
        catch (Exception)
        {
        }
        return false;
    }
    void ApplyTheme(bool night, bool save = false)
    {
        dark = night;
        foreach (var row in Palette)
        {
            var value = (System.Windows.Media.Color)ColorConverter.ConvertFromString(row[night ? 2 : 1]);
            if (!paints.ContainsKey(row[0]))
                paints[row[0]] = new SolidColorBrush(value);
            else
                paints[row[0]].Color = value;
            Application.Current.Resources[row[0]] = new SolidColorBrush(value);
        }
        if (w == null)
            return;
        var toggle = Find<Button>("Mode");
        toggle.Content = night ? "Light mode" : "Dark mode";
        toggle.ToolTip = night ? "Switch to light mode" : "Switch to dark mode";
        if (save)
            try
            {
                using (var key = Registry.CurrentUser.CreateSubKey(PrefKey))
                    key.SetValue("Mode", night ? "Dark" : "Light");
            }
            catch (Exception)
            {
                status.Text = "Theme changed for this session. Windows could not save your preference.";
            }
    }
    void SetupTheme()
    {
        Find<Button>("Mode").Click += (o, e) => ApplyTheme(!dark, true);
        ApplyTheme(dark);
    }
}
