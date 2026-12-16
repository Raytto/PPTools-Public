using System;
using System.Collections.Generic;
using Flow.Launcher.Plugin;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;

namespace PpTools {
// Let Windows perform the move/resize loop and let Flow commit its resulting settings.
internal sealed class LauncherFrame : IDisposable {
    HwndSource source;
    Border frame, grip;
    Grid header;

    readonly Func<Result,List<Result>> fileActions;
    readonly Action hide;
    FileResultMenu fileMenu;
    readonly Button gear;
    const double LogoGap = 8;
    readonly Dictionary<FrameworkElement,Thickness> originalMargins=new();
    internal LauncherFrame(Action<Button> settings, Func<Result,List<Result>> fileActions, Action hide) {
        this.fileActions=fileActions;
        this.hide=hide;
        gear=SettingsGear.Create(settings);
        gear.Height=gear.Width;
        gear.Margin=new Thickness(0,0,50+LogoGap,0);
        Application.Current.Activated += OnActivated;
        Attach();
    }
    void OnActivated(object sender, EventArgs args) => Attach();
    void Attach() {
        var window = Application.Current.MainWindow;
        if (source != null || window?.Content is not Border border ||
            window.FindName("QueryBoxArea") is not Grid query ||
            PresentationSource.FromVisual(window) is not HwndSource target) return;
        frame = border;
        header = query;
        if(window.FindName("ResultListBox") is ListBox results)
            fileMenu=new FileResultMenu(window,results,fileActions,hide);
        grip = new Border {
            Width = 34, Height = 3, CornerRadius = new CornerRadius(2),
            Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top, IsHitTestVisible = false,
            Background = SystemColors.GrayTextBrush, Opacity = .48
        };
        // Leave room for the gear beside Flow's own icon, including for long queries and the home clock.
        if(window.FindName("QueryTextBox") is TextBox box && box.Parent is FrameworkElement inputs && inputs!=header)ReserveSpace(inputs);
        if(window.FindName("ClockPanel") is FrameworkElement clock)ReserveSpace(clock);
        header.Children.Add(gear);Panel.SetZIndex(gear,19);
        header.Children.Add(grip);
        Panel.SetZIndex(grip, 20);
        source = target;
        source.AddHook(HitTest);
    }

    void ReserveSpace(FrameworkElement element){
        var m=element.Margin;originalMargins[element]=m;
        element.SetCurrentValue(FrameworkElement.MarginProperty,new Thickness(m.Left,m.Top,m.Right+36+LogoGap,m.Bottom));
    }

    IntPtr HitTest(IntPtr hwnd, int message, IntPtr wp, IntPtr lp, ref bool handled) {
        const int WM_NCHITTEST = 0x84;
        if (message != WM_NCHITTEST || !frame.IsVisible) return IntPtr.Zero;
        int packed = unchecked((int)lp.ToInt64());
        var point = frame.PointFromScreen(new Point((short)packed, (short)(packed >> 16)));
        double x = point.X, y = point.Y, width = frame.ActualWidth, height = frame.ActualHeight;
        if (x < 0 || x >= width || y < 0 || y >= height) return IntPtr.Zero;

        const double edge = 5;
        bool left = x < edge, right = x >= width - edge;
        int hit;
        if (y < edge) hit = left ? 13 : right ? 14 : 12; // HTTOPLEFT, HTTOPRIGHT, HTTOP
        else if (y >= height - edge) hit = left ? 16 : right ? 17 : 15;
        else if (left || right) hit = left ? 10 : 11;
        else if (y < 17 && !gear.IsMouseOver) hit = 2; // HTCAPTION above the editable text
        else return IntPtr.Zero;
        handled = true;
        return new IntPtr(hit);
    }
    public void Dispose() {
        Application.Current.Activated -= OnActivated;
        fileMenu?.Dispose();
        source?.RemoveHook(HitTest);
        header?.Children.Remove(grip);header?.Children.Remove(gear);
        foreach(var pair in originalMargins)pair.Key.SetCurrentValue(FrameworkElement.MarginProperty,pair.Value);
    }
}
}
