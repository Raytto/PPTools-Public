using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace PpTools {
internal static class SettingsGear {
    // Eight rounded teeth and a circular hub in a 20-DIP coordinate system.
    const string GearOutline="M8.34,3.82 L8.69,1.75 L11.31,1.75 L11.66,3.82 L13.2,4.46 L14.91,3.24 L16.76,5.09 L15.54,6.8 L16.18,8.34 L18.25,8.69 L18.25,11.31 L16.18,11.66 L15.54,13.2 L16.76,14.91 L14.91,16.76 L13.2,15.54 L11.66,16.18 L11.31,18.25 L8.69,18.25 L8.34,16.18 L6.8,15.54 L5.09,16.76 L3.24,14.91 L4.46,13.2 L3.82,11.66 L1.75,11.31 L1.75,8.69 L3.82,8.34 L4.46,6.8 L3.24,5.09 L5.09,3.24 L6.8,4.46 Z M13,10 A3,3 0 1 1 7,10 A3,3 0 1 1 13,10 Z";
    static readonly ControlTemplate Template=(ControlTemplate)XamlReader.Parse(
        "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='Button'>"+
        "<Border Name='Surface' CornerRadius='7' Background='Transparent' BorderThickness='1'>"+
        "<Canvas Width='20' Height='20' HorizontalAlignment='Center' VerticalAlignment='Center' IsHitTestVisible='False'>"+
        "<Path Name='Outline' Data='"+GearOutline+"' Stroke='#888D94' StrokeThickness='1.5' StrokeLineJoin='Round'/>"+
        "</Canvas></Border>"+
        "<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Outline' Property='Stroke' Value='{Binding Foreground, RelativeSource={RelativeSource TemplatedParent}}'/></Trigger>"+
        "<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Surface' Property='BorderBrush' Value='#888D94'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
    internal static Button Create(Action<Button> open){
        var b=new Button{Name="PpSettingsGear",
            Width=32,Height=30,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Right,
            Template=Template,ToolTip="设置",Cursor=Cursors.Hand};
        AutomationProperties.SetName(b,"设置");
        b.Click+=(s,e)=>{e.Handled=true;open(b);};return b;
    }
    internal static MenuItem Choice(string label,bool selected,Action apply){
        var item=new MenuItem{Header=label,IsCheckable=true,IsChecked=selected};
        item.Click+=(s,e)=>apply();return item;
    }
    internal static void Show(Button anchor,params Control[] items){
        var menu=new ContextMenu{PlacementTarget=anchor,Placement=PlacementMode.Bottom,
            MinWidth=164,VerticalOffset=3,Padding=new Thickness(3)};
        foreach(var item in items)menu.Items.Add(item);
        menu.IsOpen=true;
    }
}
}
