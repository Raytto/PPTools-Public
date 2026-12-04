using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Flow.Launcher.Plugin;

namespace PpTools {
// Flow 2.1.4 exposes the displayed completion and highlighted result through
// its main window. A missing control leaves the host's usual key handling in place.
internal sealed class SpaceCompletion : IDisposable {
    readonly PluginInitContext context;
    readonly InputManager input;

    internal SpaceCompletion(PluginInitContext context) {
        this.context = context;
        input = InputManager.Current;
        input.PreNotifyInput += BeforeKey;
    }

    void BeforeKey(object sender, NotifyInputEventArgs notification) {
        if (notification.StagingItem.Input is not KeyEventArgs key ||
            key.RoutedEvent != Keyboard.PreviewKeyDownEvent || key.Handled ||
            key.Key != Key.Space || Keyboard.Modifiers != ModifierKeys.None)
            return;

        var window = Application.Current.MainWindow;
        if (Keyboard.FocusedElement is not TextBox box || window == null ||
            box != window.FindName("QueryTextBox") || box.SelectionLength != 0 ||
            box.CaretIndex != box.Text.Length)
            return;

        string prefix = box.Text;
        if (prefix.Length == 0 || prefix.IndexOf(' ') >= 0 ||
            window.FindName("QueryTextSuggestionBox") is not TextBox hint || !hint.IsVisible ||
            hint.Text.Length <= prefix.Length || !hint.Text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return;

        if (window.FindName("ResultListBox") is not ListBox list || !list.IsVisible)
            return;
        var selected = list.SelectedItem;
        var result = selected?.GetType().GetProperty("Result")?.GetValue(selected) as Result;
        if (result?.PluginID != context.CurrentPluginMetadata.ID ||
            string.IsNullOrEmpty(result.AutoCompleteText) ||
            !result.AutoCompleteText.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            return;

        key.Handled = true;
        context.API.ChangeQuery(result.AutoCompleteText, true);
    }

    public void Dispose() => input.PreNotifyInput -= BeforeKey;
}}
