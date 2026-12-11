using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Flow.Launcher.Plugin;

// Temporary host-side acceptance plugin. Send keys only to the launcher's own HWND.
public sealed class SpaceAcceptance : IAsyncPlugin {
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr key, IntPtr flags);
    PluginInitContext context;
    string report;

    public Task<List<Result>> QueryAsync(Query query, CancellationToken token) => Task.FromResult(new List<Result>());

    public Task InitAsync(PluginInitContext value) {
        context = value;
        report = File.ReadAllText(Path.Combine(value.CurrentPluginMetadata.PluginDirectory, "report.txt")).Trim();
        Application.Current.Dispatcher.BeginInvoke(new Action(Run));
        return Task.CompletedTask;
    }

    async void Run() {
        await Task.Delay(3500);
        if (File.Exists(report)) return;
        void Check(string name, bool passed) => File.AppendAllText(report, (passed ? "PASS " : "FAIL ") + name + Environment.NewLine);
        try {
            context.API.ShowMainWindow();
            var window = Application.Current.MainWindow;
            var box = (TextBox)window.FindName("QueryTextBox");
            var hint = (TextBox)window.FindName("QueryTextSuggestionBox");
            var list = (ListBox)window.FindName("ResultListBox");
            var hwnd = new WindowInteropHelper(window).Handle;
            async Task Prepare(string query) {
                context.API.ChangeQuery(query, true);
                await Task.Delay(650);
                window.Activate();
                box.Focus();
                box.Select(box.Text.Length, 0);
                await Task.Delay(100);
            }
            async Task Press(int vk, int scan) {
                PostMessage(hwnd, 0x100, (IntPtr)vk, (IntPtr)(1 | (scan << 16)));
                PostMessage(hwnd, 0x101, (IntPtr)vk, new IntPtr(unchecked((int)0xc0000001) | (scan << 16)));
                await Task.Delay(450);
            }
            await Prepare("book");
            // TextBoxAutomationPeer.SetValue uses a local value, including for identical text.
            box.SetValue(TextBox.TextProperty, box.Text);
            await Prepare("calc");
            Check("programmatic query restores search binding",
                box.Text == "calc" && box.GetBindingExpression(TextBox.TextProperty) != null);
            box.SetValue(TextBox.TextProperty, box.Text);
            await Press(35, 79); // End, without changing the text
            Check("key release restores a detached query binding",
                box.GetBindingExpression(TextBox.TextProperty) != null);
            await Prepare("book");
            Check("highlighted bookmark suggestion", hint.Text.Equals("bookmark", StringComparison.OrdinalIgnoreCase));
            await Press(32, 57);
            Check("space enters bookmark", box.Text == "bookmark " && list.Items.Count > 0);
            await Press(71, 34);
            Check("type directly after completion", box.Text == "bookmark g");
            await Prepare("bookmark git");
            await Press(32, 57);
            await Press(72, 35);
            Check("multiword search", box.Text == "bookmark git h");
            await Prepare("book");
            list.SelectedIndex = 1;
            await Task.Delay(150);
            await Press(32, 57);
            Check("other selection keeps space", box.Text == "book ");
            await Prepare("book");
            box.CaretIndex = 2;
            await Press(32, 57);
            Check("mid-word space", box.Text == "bo ok");
        } catch (Exception error) {
            File.AppendAllText(report, error.ToString());
        } finally {
            context.API.ChangeQuery("", true);
            context.API.HideMainWindow();
            File.AppendAllText(report, "DONE" + Environment.NewLine);
        }
    }
}
