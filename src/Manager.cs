using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace PpTools {
internal sealed class Manager : Window {
    internal static Brush Color(string hex) => (Brush)new BrushConverter().ConvertFromString(hex);
    internal static Button Button(string text) => new Button { Content=text, Padding=new Thickness(12,5,12,5), Margin=new Thickness(0,2,7,2) };
    internal static TextBlock Heading(string title) => new TextBlock { Text=title, FontSize=23, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,16) };
    readonly Grid view;
    T Element<T>(string name) where T : FrameworkElement => (T)view.FindName(name);
    internal void ShowPlugins() => Element<RadioButton>("NavTools").IsChecked = true;

    internal Manager(LauncherSettings source, Action<LauncherSettings> apply) {
        var draft = source.Clone();
        var links = new ObservableCollection<WebLink>(draft.Links);
        Title = "ppTools · 管理";
        var area = SystemParameters.WorkArea;
        Width = Math.Min(960,area.Width); Height = Math.Min(595,area.Height);
        MinWidth = Math.Min(650,Width); MinHeight = Math.Min(380,Height);
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        PanelLook.Apply(this);
        view = PanelLook.Read<Grid>("ManagerView.xaml");
        Content = view;

        var list = Element<ListBox>("WebLinks");
        var keyword = Element<TextBox>("Keyword");
        var add = Element<Button>("AddLink");
        var note = Element<TextBlock>("PageNote");
        var plugins = Element<RadioButton>("NavTools");
        list.ItemsSource = links;
        void SelectLink() {
            bool selected = list.SelectedItem is WebLink;
            Element<StackPanel>("Editor").DataContext = list.SelectedItem;
            Element<ScrollViewer>("EditorScroll").Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
            Element<StackPanel>("EmptyEditor").Visibility = selected ? Visibility.Collapsed : Visibility.Visible;
            Element<TextBlock>("LinkCount").Text = "关键词 · " + links.Count;
        }
        list.SelectionChanged += (_,__) => SelectLink();
        list.SelectedIndex = links.Count == 0 ? -1 : 0;
        SelectLink();
        add.Click += (_,__) => {
            var item = new WebLink();
            links.Add(item); list.SelectedItem = item; list.ScrollIntoView(item); keyword.Focus();
        };
        Element<Button>("DeleteLink").Click += (_,__) => {
            int index = list.SelectedIndex;
            if (index < 0) return;
            links.RemoveAt(index);
            list.SelectedIndex = Math.Min(index,links.Count - 1);
            SelectLink();
        };

        void Page() {
            bool showTools = plugins.IsChecked == true;
            Element<Grid>("WebPage").Visibility = showTools ? Visibility.Collapsed : Visibility.Visible;
            Element<ScrollViewer>("ToolsPage").Visibility = showTools ? Visibility.Visible : Visibility.Collapsed;
            add.Visibility = showTools ? Visibility.Collapsed : Visibility.Visible;
            Element<TextBlock>("PageTitle").Text = showTools ? "插件" : "网页快开";
            note.Text = showTools ? $"已启用 {LauncherSettings.Tools.Keys.Count(draft.On)} / {LauncherSettings.Tools.Count} 项工具" : "输入关键词，打开网站或直接搜索。";
        }
        Element<RadioButton>("NavWeb").Checked += (_,__) => Page();
        plugins.Checked += (_,__) => Page();
        var cards = Element<UniformGrid>("ToolCards");
        foreach (var pair in LauncherSettings.Tools) {
            var (icon,hint) = pair.Key switch {
                "web" => ("\uE774","用关键词打开常用网站"),
                "bookmark" => ("\uE734","搜索 Chrome 和 Edge 收藏"),
                "find" => ("\uE8B7","find · 搜索本机文件"),
                "clip" => ("\uE8C8","clip · 找回文本和图片"),
                "calc" => ("\uE8EF","calc · 多行计算纸"),
                _ => ("\uECAA","按名称启动应用")
            };
            var tile = new DockPanel();
            var toggle = new CheckBox { Style=(Style)FindResource("Switch"), Tag=pair.Key, IsChecked=draft.On(pair.Key), VerticalAlignment=VerticalAlignment.Top };
            AutomationProperties.SetName(toggle,pair.Value);
            DockPanel.SetDock(toggle,Dock.Right); tile.Children.Add(toggle);
            var labels = new StackPanel();
            labels.Children.Add(new TextBlock {Text=icon, FontFamily=new FontFamily("Segoe MDL2 Assets"), FontSize=21, Foreground=Color("#23756B"), Margin=new Thickness(0,1,0,10)});
            labels.Children.Add(new TextBlock {Text=pair.Value, FontSize=15, FontWeight=FontWeights.SemiBold, TextWrapping=TextWrapping.Wrap});
            labels.Children.Add(new TextBlock {Text=hint, FontSize=12, Foreground=Color("#57716D"), Margin=new Thickness(0,4,0,0), TextWrapping=TextWrapping.Wrap});
            tile.Children.Add(labels);
            var card=PanelLook.Card(this,tile,new Thickness(14));
            card.Margin=new Thickness(0,0,8,8); cards.Children.Add(card);
            toggle.Checked += (_,__) => { draft.Disabled.Remove(pair.Key); Page(); };
            toggle.Unchecked += (_,__) => { if(draft.On(pair.Key))draft.Disabled.Add(pair.Key); Page(); };
        }
        Page();
        Element<Button>("SaveSettings").Click += (_,__) => {
            try { draft.Links=links.ToList(); apply(draft); Close(); }
            catch(Exception ex) { Element<TextBlock>("Message").Text=ex.Message; }
        };
    }
}
}
