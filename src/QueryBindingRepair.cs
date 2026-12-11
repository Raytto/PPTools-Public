using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;

namespace PpTools {
// Flow 2.1.4 uses a one-way binding from QueryText to the search box.
// UI Automation can replace it with a local value, even when setting the same text.
// See Flow-Launcher/Flow.Launcher#4769.
internal sealed class QueryBindingRepair : IDisposable {
    readonly Application app;
    TextBox box;
    INotifyPropertyChanged model;
    BindingBase binding;

    internal QueryBindingRepair(Application app) {
        this.app = app;
        app.Activated += OnActivated;
        Attach();
    }

    void OnActivated(object sender, EventArgs args) => Attach();

    void Attach() {
        var window = app.MainWindow;
        if (box != null || window?.GetType().FullName != "Flow.Launcher.MainWindow" ||
            window.GetType().Assembly.GetName().Version != new Version(2, 1, 4, 0) ||
            window.FindName("QueryTextBox") is not TextBox query ||
            query.DataContext is not INotifyPropertyChanged source) return;

        box = query;
        model = source;
        binding = BindingOperations.GetBindingBase(box, TextBox.TextProperty)
            ?? new Binding("QueryText") { Mode = BindingMode.OneWay };
        PropertyChangedEventManager.AddHandler(model, QueryChanged, "QueryText");
        box.PreviewKeyUp += BeforeHostKeyUp;
        Restore();
    }

    void QueryChanged(object sender, PropertyChangedEventArgs args) {
        if (app.Dispatcher.CheckAccess()) Restore();
        else app.Dispatcher.BeginInvoke(new Action(Restore));
    }

    void BeforeHostKeyUp(object sender, KeyEventArgs args) => Restore();

    void Restore() {
        if (box != null && !BindingOperations.IsDataBound(box, TextBox.TextProperty))
            BindingOperations.SetBinding(box, TextBox.TextProperty, binding);
    }

    public void Dispose() {
        app.Activated -= OnActivated;
        if (box == null) return;
        PropertyChangedEventManager.RemoveHandler(model, QueryChanged, "QueryText");
        box.PreviewKeyUp -= BeforeHostKeyUp;
        box = null;
    }
}
}
