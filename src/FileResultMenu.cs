using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Flow.Launcher.Plugin;

namespace PpTools {
internal sealed class FileResultMenu : IDisposable {
    readonly Window window;
    readonly ListBox list;
    readonly Func<Result,List<Result>> actions;
    readonly Action hide;
    Result pressed;
    ContextMenu popup;

    internal FileResultMenu(Window window, ListBox list, Func<Result,List<Result>> actions, Action hide) {
        this.window = window;
        this.list = list;
        this.actions = actions;
        this.hide = hide;
        // Intercept during tunneling, before Flow's result control enters its action page.
        window.PreviewMouseDown += Down;
        window.PreviewMouseUp += Up;
    }

    Result Hit(MouseButtonEventArgs e, out ListBoxItem row) {
        row = e.OriginalSource is DependencyObject element
            ? ItemsControl.ContainerFromElement(list, element) as ListBoxItem : null;
        var model = row?.DataContext;
        return model?.GetType().GetProperty("Result")?.GetValue(model) as Result;
    }

    void Down(object sender, MouseButtonEventArgs e) {
        pressed = null;
        if (e.ChangedButton != MouseButton.Right) return;
        var result = Hit(e, out var row);
        if (result?.ContextData is not FileHit) return;
        pressed = result;
        row.IsSelected = true;
        e.Handled = true;
    }

    void Up(object sender, MouseButtonEventArgs e) {
        if (e.ChangedButton != MouseButton.Right || pressed == null) return;
        var target = pressed;
        pressed = null;
        e.Handled = true;
        if (Hit(e, out var row) != target) return;
        var point = e.GetPosition(row);
        popup = new ContextMenu { PlacementTarget = row, Placement = PlacementMode.RelativePoint,
            HorizontalOffset = point.X, VerticalOffset = point.Y, MinWidth = 175 };
        foreach (var action in actions(target)) {
            var item = new MenuItem { Header = action.Title };
            item.Click += (_,__) => { if (action.Action(new ActionContext())) hide(); };
            popup.Items.Add(item);
        }
        popup.Closed += (_,__) => popup = null;
        popup.IsOpen = true;
    }

    public void Dispose() {
        window.PreviewMouseDown -= Down;
        window.PreviewMouseUp -= Up;
        if (popup != null) popup.IsOpen = false;
    }
}
}
