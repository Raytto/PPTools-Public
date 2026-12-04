using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PpTools {
internal sealed class ClipPanel : Window {
    readonly TextBox search=new() { Name="ClipSearch", FontSize=16, Padding=new Thickness(7) };
    readonly ListBox list=new() { Name="ClipList", DisplayMemberPath="Summary", HorizontalContentAlignment=HorizontalAlignment.Stretch };
    readonly ComboBox type=new() { Name="ClipType",ItemsSource=new[]{"全部","文本","图片"},SelectedIndex=0, MinWidth=90, Margin=new Thickness(8,0,0,0) };
    readonly ContentControl preview=new() { Margin=new Thickness(14,0,0,0) };
    readonly ClipboardHistory history;
    readonly DispatcherTimer timer=new() { Interval=TimeSpan.FromSeconds(1) };
    List<Clip> last;
    internal ClipPanel(ClipboardHistory store,Action<Clip,bool> restore) {
        history=store;Title="ppTools · 剪贴板"; Width=790;Height=460;MinWidth=530;MinHeight=270;WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Manager.Color("#F7F8FA");var layout=new DockPanel {Margin=new Thickness(18)};Content=layout;
        var head=Manager.Heading("剪贴板历史");DockPanel.SetDock(head,Dock.Top);layout.Children.Add(head);
        var bar=new DockPanel {Margin=new Thickness(0,0,0,10)};DockPanel.SetDock(bar,Dock.Top);layout.Children.Add(bar);
        DockPanel.SetDock(type,Dock.Right);bar.Children.Add(type);bar.Children.Add(search);
        var hint=new TextBlock {Text="↑ ↓ 选择    Enter 粘贴    Ctrl+C 复制    Ctrl+1/2/3 切换类型    Esc 关闭",Margin=new Thickness(0,12,0,0),TextWrapping=TextWrapping.Wrap};
        DockPanel.SetDock(hint,Dock.Bottom);layout.Children.Add(hint);
        var body=new Grid();body.ColumnDefinitions.Add(new ColumnDefinition());body.ColumnDefinitions.Add(new ColumnDefinition());layout.Children.Add(body);
        body.Children.Add(list);Grid.SetColumn(preview,1);body.Children.Add(preview);
        void Use(bool paste){if(list.SelectedItem is Clip c)restore(c,paste);}
        search.TextChanged+=(s,e)=>Refresh();type.SelectionChanged+=(s,e)=>Refresh();
        list.SelectionChanged+=(s,e)=>ShowPreview();list.MouseDoubleClick+=(s,e)=>Use(true);
        PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape)Close();
            else if(e.Key==Key.Enter)Use(true);
            else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key==Key.C)Use(false);
            else if(Keyboard.Modifiers==ModifierKeys.Control && e.Key>=Key.D1 && e.Key<=Key.D3)type.SelectedIndex=(int)e.Key-(int)Key.D1;
            else if((e.Key==Key.Down||e.Key==Key.Up)&&list.Items.Count>0){list.SelectedIndex=Math.Clamp(list.SelectedIndex+(e.Key==Key.Down?1:-1),0,list.Items.Count-1);list.ScrollIntoView(list.SelectedItem);}
            else return;
            e.Handled=true;
        };
        timer.Tick+=(s,e)=>Refresh();Loaded+=(s,e)=>timer.Start(); Closed+=(s,e)=>timer.Stop();
    }
    internal void Start(string q){search.Text=q;Refresh();search.Focus();search.SelectAll();}
    void Refresh(){
        var items=history.Search(search.Text,type.SelectedIndex==0?(bool?)null:type.SelectedIndex==2);
        if(last!=null && last.SequenceEqual(items))return;
        var path=(list.SelectedItem as Clip)?.Path;last=items;list.ItemsSource=items;
        list.SelectedItem=items.FirstOrDefault(i=>i.Path==path)??items.FirstOrDefault();ShowPreview();
    }
    void ShowPreview(){
        if(list.SelectedItem is not Clip c){preview.Content=new TextBlock{Text="没有匹配的记录"};return;}
        var panel=new DockPanel();preview.Content=panel;
        var date=new TextBlock {Text=c.Time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"),Margin=new Thickness(0,0,0,8)};
        DockPanel.SetDock(date,Dock.Top);panel.Children.Add(date);
        if(!c.Image){panel.Children.Add(new TextBox {Text=c.Text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Padding=new Thickness(7),VerticalScrollBarVisibility=ScrollBarVisibility.Auto});return;}
        try{using var stream=File.OpenRead(c.Path);var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.DecodePixelWidth=600;img.StreamSource=stream;img.EndInit();img.Freeze();
            panel.Children.Add(new Image {Source=img,Stretch=Stretch.Uniform});}
        catch(Exception ex) when(ex is IOException || ex is NotSupportedException || ex is FormatException){panel.Children.Add(new TextBlock {Text="图片预览暂不可用"});}
    }
}
}