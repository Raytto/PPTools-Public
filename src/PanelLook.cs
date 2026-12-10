using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PpTools {
internal static class PanelLook {
    internal static T Read<T>(string name) {
        using var stream = typeof(PanelLook).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException("Missing UI resource: " + name);
        return (T)XamlReader.Load(stream);
    }

    internal static void Apply(Control root) {
        root.Resources.MergedDictionaries.Add(Read<ResourceDictionary>("PanelTheme.xaml"));
        root.FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
        root.FontSize = 14;
        root.Foreground = (Brush)root.FindResource("Ink");
        root.Background = Manager.Color("#F3F7F6");
        root.UseLayoutRounding = true;
        if (root is Window window) {
            var icon = Path.Combine(Path.GetDirectoryName(typeof(PanelLook).Assembly.Location), "icon.png");
            if (File.Exists(icon)) window.Icon = new BitmapImage(new Uri(icon));
        }
    }

    internal static Border Card(Control owner, UIElement content, Thickness padding) =>
        new Border { Style=(Style)owner.FindResource("Card"), Padding=padding, Child=content };
}
}
