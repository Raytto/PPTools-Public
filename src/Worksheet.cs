using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PpTools {
internal sealed class Arithmetic {
    readonly string s; int i;
    Arithmetic(string value){s=value.Replace('×','*').Replace('÷','/').Replace('−','-');}
    internal static string Calculate(string value){
        if(string.IsNullOrWhiteSpace(value))return "";
        if(value.Length>2048)return "表达式过长";
        try{
            var p=new Arithmetic(value);double result=p.Expression(0,0);p.Space();
            if(p.i!=p.s.Length || !double.IsFinite(result))return "无有效结果";
            return result.ToString("G15",CultureInfo.InvariantCulture);
        }catch(FormatException){return "表达式未完成";}
    }
    void Space(){while(i<s.Length&&char.IsWhiteSpace(s[i]))i++;}
    double NamedValue(int depth){
        int start=i;
        while(i<s.Length&&(char.IsAsciiLetter(s[i])||s[i]=='π'))i++;
        string name=s.Substring(start,i-start).ToLowerInvariant();
        if(name=="pi"||name=="π")return Math.PI;
        if(name=="e")return Math.E;
        Space();if(i>=s.Length||s[i++]!='(')throw new FormatException();
        var args=new List<double>();
        do{args.Add(Expression(0,depth+1));Space();if(i>=s.Length)throw new FormatException();}while(s[i++]==',');
        if(s[i-1]!=')')throw new FormatException();
        double x=args[0];int count=args.Count;
        return name switch{
            "sin" when count==1=>Math.Sin(x),"cos" when count==1=>Math.Cos(x),"tan" when count==1=>Math.Tan(x),
            "sqrt" when count==1=>Math.Sqrt(x),"abs" when count==1=>Math.Abs(x),
            "floor" when count==1=>Math.Floor(x),"ceil" when count==1=>Math.Ceiling(x),
            "round" when count==1=>Math.Round(x,MidpointRounding.AwayFromZero),
            "round" when count==2&&args[1]==Math.Truncate(args[1])&&args[1]>=0&&args[1]<=15=>Math.Round(x,(int)args[1],MidpointRounding.AwayFromZero),
            "ln" when count==1=>Math.Log(x),"log" when count==1=>Math.Log10(x),"log" when count==2=>Math.Log(x,args[1]),
            "pow" when count==2=>Math.Pow(x,args[1]),"min"=>args.Min(),"max"=>args.Max(),"sum"=>args.Sum(),"avg"=>args.Average(),
            _=>throw new FormatException()
        };
    }
    double Expression(int min,int depth){
        if(depth>100)throw new FormatException();
        Space();if(i>=s.Length)throw new FormatException();
        double v;
        if(s[i]=='+'||s[i]=='-'){var sign=s[i++];v=Expression(3,depth+1)*(sign=='-'?-1:1);}
        else if(s[i]=='('){i++;v=Expression(0,depth+1);Space();if(i>=s.Length||s[i++]!=')')throw new FormatException();}
        else if(char.IsAsciiLetter(s[i])||s[i]=='π')v=NamedValue(depth);
        else{int start=i;while(i<s.Length&&(char.IsAsciiDigit(s[i])||s[i]=='.'))i++;
            if(i<s.Length&&(s[i]=='e'||s[i]=='E')){i++;if(i<s.Length&&(s[i]=='+'||s[i]=='-'))i++;while(i<s.Length&&char.IsAsciiDigit(s[i]))i++;}
            if(!double.TryParse(s.Substring(start,i-start),NumberStyles.Float,CultureInfo.InvariantCulture,out v))throw new FormatException();}
        while(true){Space();if(i==s.Length)return v;char op=s[i];
            if(op=='%'){i++;v/=100;continue;}
            int prec=(op=='+'||op=='-')?1:(op=='*'||op=='/')?2:op=='^'?3:-1;
            if(prec<min)return v;i++;double r=Expression(prec+(op=='^'?0:1),depth+1);
            v=op=='+'?v+r:op=='-'?v-r:op=='*'?v*r:op=='/'?v/r:Math.Pow(v,r);
        }
    }
}
internal sealed class Worksheet : Window {
    readonly StackPanel sheet=new StackPanel();
    readonly List<TextBox> expressions=new List<TextBox>();
    readonly List<TextBox> results=new();
    readonly List<Grid> rows=new();
    int current=-1;
    readonly TextBlock help=new TextBlock{Margin=new Thickness(0,12,0,0),FontSize=11,Foreground=Manager.Color("#687B83"),TextWrapping=TextWrapping.Wrap};
    const string Instructions="点击任意一行，按 Ctrl+C 复制该行结果。";
    void SelectRow(int index){
        if(current>=0)rows[current].Background=Brushes.White;
        current=index;rows[index].Background=Manager.Color("#E5F2F1");help.Text=Instructions;
    }
    void CopyResult(){
        if(current<0)return;
        var value=results[current].Text;
        if(!double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out _)){help.Text="当前行还没有可复制的结果";return;}
        try{ClipboardWriter.Text(new System.Windows.Interop.WindowInteropHelper(this).Handle,value);help.Text="已复制第 "+(current+1)+" 行结果 · "+value;}
        catch(System.Runtime.InteropServices.ExternalException){help.Text="系统剪贴板正忙，请再按一次 Ctrl+C";}
    }
    internal Worksheet(){
        PanelLook.Apply(this);Title="计算器";var area=SystemParameters.WorkArea;Width=Math.Min(1020,area.Width*.94);Height=Math.Min(660,area.Height*.9);MinWidth=Math.Min(510,Width);MinHeight=Math.Min(280,Height);WindowStartupLocation=WindowStartupLocation.CenterScreen;
        Background=Manager.Color("#F3F7F6");Foreground=Manager.Color("#193940");
        var outer=new DockPanel{Margin=new Thickness(26,20,26,16)};
        var top=new DockPanel{Margin=new Thickness(0,0,0,12)};
        var add=new Button{Content="添加一行",Padding=new Thickness(10,4,10,4)};add.Click+=(a,b)=>Add("").Focus();
        DockPanel.SetDock(add,Dock.Right);top.Children.Add(add);
        var functions=Manager.Button("函数 ▾");DockPanel.SetDock(functions,Dock.Right);top.Children.Add(functions);
        var menu=new ContextMenu {PlacementTarget=functions,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom};
        foreach(var (name,usage) in new[]{("sin","正弦 · 弧度"),("cos","余弦 · 弧度"),("tan","正切 · 弧度"),("sqrt","平方根"),("abs","绝对值"),("round","四舍五入 · 可指定小数位"),("floor","向下取整"),("ceil","向上取整"),("min","最小值"),("max","最大值"),("sum","求和"),("avg","平均值"),("pow","幂 · 底数, 指数"),("ln","自然对数"),("log","对数 · 默认以 10 为底"),("pi","圆周率"),("e","自然常数")}){
            var option=new MenuItem{Header=name+"   "+usage};menu.Items.Add(option);
            option.Click+=(s,e)=>{
                var box=expressions[Math.Max(0,current)];int pos=box.SelectionStart;string sel=box.SelectedText;
                bool constant=name=="pi"||name=="e";string replacement=constant?name:name+"("+sel+")";
                box.SelectedText=replacement;box.Focus();box.Select(pos+replacement.Length-(constant||sel.Length>0?0:1),0);
            };
        }
        functions.ContextMenu=menu;functions.Click+=(s,e)=>menu.IsOpen=true;
        top.Children.Add(new TextBlock{Text="计算器",FontSize=26,FontWeight=FontWeights.SemiBold});
        DockPanel.SetDock(top,Dock.Top);outer.Children.Add(top);
        help.Text=Instructions;
        DockPanel.SetDock(help,Dock.Bottom);outer.Children.Add(help);
        outer.Children.Add(new ScrollViewer{Content=sheet,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});Content=outer;
        for(int n=0;n<6;n++)Add("");Loaded+=(a,b)=>expressions[0].Focus();
        PreviewKeyDown+=(a,e)=>{
            if(e.Key==Key.C && Keyboard.Modifiers==ModifierKeys.Control){CopyResult();e.Handled=true;return;}
            if((e.Key==Key.Up||e.Key==Key.Down)&&current>=0){expressions[Math.Clamp(current+(e.Key==Key.Up?-1:1),0,expressions.Count-1)].Focus();e.Handled=true;return;}
            if(e.Key==Key.Escape){Hide();e.Handled=true;}};
    }
    TextBox Add(string initial){
        int index=expressions.Count;var row=new Grid{Margin=new Thickness(0,4,0,4),Background=Brushes.White,MinHeight=46};
        foreach(var w in new[]{new GridLength(48),new GridLength(2,GridUnitType.Star),new GridLength(1,GridUnitType.Star)})
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=w});
        var label=new TextBlock{Text=(index+1).ToString(),VerticalAlignment=VerticalAlignment.Center};
        var input=new TextBox{Text=initial,FontSize=16,Padding=new Thickness(5),VerticalContentAlignment=VerticalAlignment.Center};
        var output=new TextBox{IsReadOnly=true,FontSize=15,Padding=new Thickness(5),Text=Arithmetic.Calculate(initial)};
        input.Background=Brushes.Transparent;input.BorderThickness=new Thickness(0);input.FontFamily=new FontFamily("Consolas");
        output.Background=Brushes.Transparent;output.BorderThickness=new Thickness(0);output.VerticalContentAlignment=VerticalAlignment.Center;output.FontWeight=FontWeights.SemiBold;output.Foreground=Manager.Color("#17675E");
        label.HorizontalAlignment=HorizontalAlignment.Center;label.Foreground=Manager.Color("#687D81");
        output.HorizontalContentAlignment=HorizontalAlignment.Right;output.Padding=new Thickness(8,4,18,4);
        rows.Add(row);results.Add(output);
        row.GotKeyboardFocus+=(s,e)=>SelectRow(index);
        row.PreviewMouseDown+=(s,e)=>{SelectRow(index);if(e.OriginalSource==row||e.OriginalSource==label)input.Focus();};
        row.Children.Add(label);row.Children.Add(input);row.Children.Add(output);
        Grid.SetColumn(input,1);Grid.SetColumn(output,2);
        expressions.Add(input);
        row.Margin=new Thickness(0);
        var card=PanelLook.Card(this,row,new Thickness(4));
        card.Margin=new Thickness(0,3,0,3);sheet.Children.Add(card);
        void Next(bool insert){
            if(insert && !double.TryParse(output.Text,NumberStyles.Float,CultureInfo.InvariantCulture,out _))return;
            var target=index+1<expressions.Count?expressions[index+1]:Add("");target.Focus();
            if(insert){target.SelectedText=output.Text;target.CaretIndex=target.SelectionStart+target.SelectionLength;target.SelectionLength=0;}
            target.BringIntoView();
        }
        input.TextChanged+=(a,b)=>output.Text=Arithmetic.Calculate(input.Text);
        input.KeyDown+=(a,e)=>{if(e.Key==Key.Enter){Next(Keyboard.Modifiers.HasFlag(ModifierKeys.Control));e.Handled=true;}};
        return input;
    }
}}
