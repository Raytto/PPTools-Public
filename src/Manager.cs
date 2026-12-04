using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;

namespace PpTools {
internal sealed class Manager : Window {
    internal static Brush Color(string hex) => (Brush)new BrushConverter().ConvertFromString(hex);
    internal static Button Button(string text) => new Button { Content=text, Padding=new Thickness(12,5,12,5), Margin=new Thickness(0,2,7,2) };
    internal static TextBlock Heading(string title) => new TextBlock { Text=title, FontSize=23, FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,0,0,16) };
    internal Manager(LauncherSettings source,Action<LauncherSettings> apply) {
        var draft = source.Clone(); var rows = new ObservableCollection<WebLink>(draft.Links);
        Title="ppTools · 管理"; Width=960; Height=540; MinWidth=650; MinHeight=350;
        WindowStartupLocation=WindowStartupLocation.CenterScreen; Background=Color("#F7F8FA");
        var layout=new DockPanel { Margin=new Thickness(22) }; Content=layout;
        var heading=Heading("ppTools 管理"); DockPanel.SetDock(heading,Dock.Top); layout.Children.Add(heading);
        var footer=new DockPanel { Margin=new Thickness(0,12,0,0) }; DockPanel.SetDock(footer,Dock.Bottom); layout.Children.Add(footer);
        var save=Button("保存"); save.Name="SaveSettings"; DockPanel.SetDock(save,Dock.Right); footer.Children.Add(save);
        var message=new TextBlock { VerticalAlignment=VerticalAlignment.Center, Foreground=Color("#87461A"),TextWrapping=TextWrapping.Wrap }; footer.Children.Add(message);
        var tabs=new TabControl(); layout.Children.Add(tabs);
        var web=new DockPanel { Margin=new Thickness(10) }; tabs.Items.Add(new TabItem {Header="网页快开",Content=web});
        var bar=new StackPanel {Orientation=Orientation.Horizontal}; DockPanel.SetDock(bar,Dock.Top);web.Children.Add(bar);
        var add=Button("添加关键词");var remove=Button("删除选中");bar.Children.Add(add);bar.Children.Add(remove);
        var hint=new TextBlock {Text="双击单元格编辑。搜索网址可用 {query} 代入输入的文字。", Margin=new Thickness(0,6,0,8),TextWrapping=TextWrapping.Wrap};DockPanel.SetDock(hint,Dock.Top);web.Children.Add(hint);
        var grid=new DataGrid { Name="WebLinks", ItemsSource=rows,AutoGenerateColumns=false,CanUserAddRows=false,CanUserDeleteRows=false,SelectionMode=DataGridSelectionMode.Single,RowHeaderWidth=0,RowHeight=31,GridLinesVisibility=DataGridGridLinesVisibility.Horizontal,AlternatingRowBackground=Color("#F6F8FA") };
        DataGridTextColumn Col(string label,string prop,double width) => new DataGridTextColumn {Header=label,Binding=new Binding(prop){UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},Width=new DataGridLength(width,DataGridLengthUnitType.Star)};
        grid.Columns.Add(new DataGridCheckBoxColumn {Header="启用",Binding=new Binding("Enabled")});
        grid.Columns.Add(Col("关键词","Keyword",1.2));grid.Columns.Add(Col("打开网址","Url",2.8));grid.Columns.Add(Col("搜索网址（可选）","SearchUrl",1.7));
        grid.Columns.Add(new DataGridComboBoxColumn {Header="浏览器",ItemsSource=new[]{"default","chrome"},SelectedItemBinding=new Binding("Browser")});
        web.Children.Add(grid);
        add.Click+=(s,e)=>{var item=new WebLink();rows.Add(item);grid.SelectedItem=item;grid.ScrollIntoView(item);grid.CurrentCell=new DataGridCellInfo(item,grid.Columns[1]);grid.Focus();grid.BeginEdit();};
        remove.Click+=(s,e)=>{if(grid.SelectedItem is WebLink link)rows.Remove(link);};
        var tools=new StackPanel {Margin=new Thickness(18)};tabs.Items.Add(new TabItem {Header="插件",Content=tools});
        foreach(var pair in LauncherSettings.Tools){
            var box=new CheckBox {Content=pair.Value,Tag=pair.Key,IsChecked=draft.On(pair.Key),FontSize=15,Margin=new Thickness(0,5,0,7)};
            box.Unchecked+=(s,e)=>{if(draft.On(pair.Key))draft.Disabled.Add(pair.Key);};box.Checked+=(s,e)=>draft.Disabled.Remove(pair.Key);tools.Children.Add(box);
        }
        save.Click+=(s,e)=>{try{grid.CommitEdit(DataGridEditingUnit.Cell,true);grid.CommitEdit(DataGridEditingUnit.Row,true);draft.Links=rows.ToList();apply(draft);Close();}
            catch(Exception ex){message.Text=ex.Message;}};
    }
}
}