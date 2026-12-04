// Temporary integration plugin, compiled only by the local acceptance runner.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Flow.Launcher.Plugin;

public class FlowAcceptance : IAsyncPlugin {
    PluginInitContext ctx;
    string output;
    const string PluginId="856EFC6F675247808AE4594EC97EA196";
    public Task<List<Result>> QueryAsync(Query q,CancellationToken token)=>Task.FromResult(new List<Result>());
    public Task InitAsync(PluginInitContext context){
        ctx=context;output=File.ReadAllText(Path.Combine(context.CurrentPluginMetadata.PluginDirectory,"destination.txt")).Trim();
        Application.Current.Dispatcher.BeginInvoke(new Action(Run));return Task.CompletedTask;
    }
    void Check(bool pass,string name)=>File.AppendAllText(output,(pass?"PASS ":"FAIL ")+name+Environment.NewLine);
    List<Result> Rows(){
        var vm=Application.Current.MainWindow.DataContext;
        var view=vm.GetType().GetProperty("Results").GetValue(vm);
        var rows=(IEnumerable)view.GetType().GetProperty("Results").GetValue(view);
        return rows.Cast<object>().Select(row=>(Result)row.GetType().GetProperty("Result").GetValue(row)).ToList();
    }
    static List<Result> Own(List<Result> rows)=>rows.Where(r=>string.Equals(r.PluginID,PluginId,StringComparison.OrdinalIgnoreCase)).ToList();
    async Task<List<Result>> Search(string q,Func<List<Result>,bool> ready){
        ctx.API.ChangeQuery(q,true);var items=new List<Result>();
        for(int i=0;i<40;i++){await Task.Delay(100);items=Rows();if(ready(items))break;}
        return items;
    }
    static IEnumerable<T> Descendants<T>(DependencyObject root) where T:DependencyObject {
        for(int i=0;i<VisualTreeHelper.GetChildrenCount(root);i++){
            var c=VisualTreeHelper.GetChild(root,i);if(c is T t)yield return t;
            foreach(var item in Descendants<T>(c))yield return item;
        }
    }
    async void Run(){
        if(File.Exists(output))return;
        try{
            await Task.Delay(4000);ctx.API.ShowMainWindow();Check(Application.Current.MainWindow.IsVisible,"host panel visible");
            var b=await Search("B",rs=>rs.Any(r=>r.Title=="bookmark"));
            Check(b.Count>0&&b[0].Title=="bookmark","B prioritizes bookmark");
            var entry=b.FirstOrDefault(r=>r.Title=="bookmark");
            if(entry!=null){entry.Action(new ActionContext());await Task.Delay(600);
                Check(Own(Rows()).Any(r=>r.SubTitle.StartsWith("Chrome")),"B enters real Chrome bookmarks");}
            var marks=Own(await Search("bookmark github.com",rs=>Own(rs).Any(r=>r.SubTitle.Contains("github.com"))));
            Check(marks.Any(r=>r.SubTitle.StartsWith("Chrome")),"real account bookmark search");
            foreach(var item in new[]{("文件大小","cab"),("文件名","abc"),("创建时间","bac"),("最近使用","b")}){
                var menu=Own(await Search("find 排序",rs=>Own(rs).Any(r=>r.Title.EndsWith(item.Item1))));
                var choice=menu.FirstOrDefault(r=>r.Title.EndsWith(item.Item1));if(choice==null){Check(false,item.Item1);continue;}
                choice.Action(new ActionContext());await Task.Delay(250);
                var files=Own(await Search("find pptoolsfixture",rs=>Own(rs).Count(r=>r.Title.StartsWith("pptoolsfixture"))>=3));
                var order=string.Concat(files.Where(r=>r.Title.StartsWith("pptoolsfixture")).Select(r=>r.Title.Substring("pptoolsfixture".Length,1)));
                Check(order.StartsWith(item.Item2),"sort "+item.Item1+" "+order);
            }
            var cal=Own(await Search("calc",rs=>Own(rs).Any(r=>r.Title.Contains("计算器")))).FirstOrDefault();
            if(cal!=null){cal.Action(new ActionContext());await Task.Delay(300);}
            var sheet=Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w.Title=="计算器");
            if(sheet!=null){
                var t=Descendants<TextBox>(sheet).ToList();var fields=t.Where(x=>!x.IsReadOnly).ToList();var ans=t.Where(x=>x.IsReadOnly).ToList();
                fields[0].Text="(8+4)*2";
                fields[1].Text="round(3+3+2^2+sin(3),6)";
                Check(ans[0].Text=="24"&&ans[1].Text=="10.14112","worksheet arithmetic and radians");
                Check(!Descendants<Button>(sheet).Any(x=>Equals(x.Content,"带入下一行")),"worksheet has no per-row action button");sheet.Close();
            }else Check(false,"worksheet appeared");
            ctx.API.ShowMainWindow();
            Func<List<Result>,Result> notepad=rs=>rs.FirstOrDefault(r=>(string.Equals(r.PluginID,"791FC278BA414111B8D1886DFE447410",StringComparison.OrdinalIgnoreCase)||r.SubTitle.StartsWith("应用 · "))&&(r.Title.Contains("记事本")||r.Title.Equals("Notepad",StringComparison.OrdinalIgnoreCase)||r.Title.Contains("ppToolsFixtureEditor")));
            var apps=await Search("notepad",rs=>notepad(rs)!=null);var note=notepad(apps);
            if(note==null)note=notepad(await Search("记事本",rs=>notepad(rs)!=null));
            if(note==null)note=notepad(await Search("ppToolsFixtureEditor",rs=>notepad(rs)!=null));
            if(note==null){
                foreach(var probe in new[]{"notepad","记事本","Everything","Chrome","ppToolsFixtureEditor"}){
                    await Search(probe,rs=>false);var visible=Rows();
                    File.AppendAllText(output,"DIAG "+probe+" "+string.Join(",",visible.GroupBy(r=>r.PluginID).Select(g=>g.Key+"="+g.Count()))+"\n");
                }
            }
            Check(note!=null,"app launcher finds Notepad");
            if(note!=null){var ids=System.Diagnostics.Process.GetProcessesByName("notepad").Select(p=>p.Id).ToHashSet();note.Action(new ActionContext());await Task.Delay(1000);Check(System.Diagnostics.Process.GetProcessesByName("notepad").Any(p=>!ids.Contains(p.Id)),"app action opens Notepad");}
            ctx.API.ShowMainWindow();await ClipboardChecks();
        }catch(Exception e){File.AppendAllText(output,"ERROR "+e+Environment.NewLine);}
        finally{ctx.API.ChangeQuery("",true);ctx.API.HideMainWindow();File.AppendAllText(output,"FINISHED\n");}
    }
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w,out uint pid);
    async Task TestPaste(){
        string fixture=Path.Combine(Path.GetDirectoryName(output),"PasteFixture.exe");
        if(!File.Exists(fixture))return;
        using var target=System.Diagnostics.Process.Start(fixture);
        for(int i=0;i<50;i++){GetWindowThreadProcessId(GetForegroundWindow(),out uint pid);if(pid==target.Id)break;await Task.Delay(100);}
        GetWindowThreadProcessId(GetForegroundWindow(),out uint before);
        if(before!=(uint)target.Id){Check(false,"fixture focus");target.CloseMainWindow();return;}
        await Task.Delay(200);ctx.API.ShowMainWindow();
        var search=Own(await Search("clip 中文检索",rows=>Own(rows).Any(r=>r.Title=="ppToolsFixture-中文检索")));
        GetWindowThreadProcessId(GetForegroundWindow(),out uint current);
        var entry=search.FirstOrDefault(r=>r.Title=="ppToolsFixture-中文检索");
        File.AppendAllText(output,"PASTE probe enter="+(entry!=null)+" foreground="+(current==(uint)Environment.ProcessId?"host":current==(uint)target.Id?"fixture":"another window")+"\n");
        if(current==(uint)Environment.ProcessId || current==(uint)target.Id)entry?.Action(new ActionContext());
        var proof=Path.Combine(Path.GetDirectoryName(output),"paste-received.ok");
        for(int i=0;i<35&&!File.Exists(proof);i++)await Task.Delay(100);
        Check(File.Exists(proof),"selected clipboard text pasted into originating editor");
        if(!target.HasExited)target.CloseMainWindow();
    }
    static async Task WithClipboard(Action op){
        for(int i=0;;i++){
            try{op();return;}
            catch(System.Runtime.InteropServices.ExternalException) when(i<8){await Task.Delay(60*(i+1));}
        }
    }
    async Task ClipboardChecks(){
        const string sample="ppToolsFixture-中文检索";IDataObject old=null;await WithClipboard(()=>old=Clipboard.GetDataObject());uint last=0;
        try{
            var owner=new System.Windows.Interop.WindowInteropHelper(Application.Current.MainWindow).Handle;
            await WithClipboard(()=>PpTools.ClipboardWriter.Text(owner,sample));last=GetClipboardSequenceNumber();await Task.Delay(450);
            var text=await Search("clip 中文检索",rs=>Own(rs).Any(r=>r.Title==sample));
            Check(Own(text).Any(r=>r.Title==sample),"OS clipboard capture and Chinese text search");
            if(last==GetClipboardSequenceNumber()){await TestPaste();if(Clipboard.ContainsText()&&Clipboard.GetText()==sample)last=GetClipboardSequenceNumber();}
            if(GetClipboardSequenceNumber()!=last)return;
            var image=BitmapSource.Create(1,1,96,96,PixelFormats.Bgra32,null,new byte[]{77,131,205,255},4);
            using var encoded=new MemoryStream();var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(image));encoder.Save(encoded);
            await WithClipboard(()=>PpTools.ClipboardWriter.Image(owner,encoded.ToArray()));last=GetClipboardSequenceNumber();await Task.Delay(500);
            var imgs=Own(await Search("clip 图片",rs=>Own(rs).Any(r=>r.Title=="图片")));
            var exact=imgs.FirstOrDefault(r=>{if(r.Title!="图片"||!File.Exists(r.IcoPath))return false;
                using var f=File.OpenRead(r.IcoPath);var img=new PngBitmapDecoder(f,BitmapCreateOptions.None,BitmapCacheOption.OnLoad).Frames[0];
                if(img.PixelWidth!=1||img.PixelHeight!=1)return false;
                var rgb=new FormatConvertedBitmap(img,PixelFormats.Bgra32,null,0);var px=new byte[4];rgb.CopyPixels(px,4,0);return px[0]==77&&px[1]==131&&px[2]==205;});
            Check(exact!=null,"OS image capture with matching pixels");
            if(exact!=null&&last==GetClipboardSequenceNumber()){
                var plugin=ctx.API.GetAllPlugins().First(p=>p.Metadata.ID==PluginId);
                var restore=((IContextMenu)plugin.Plugin).LoadContextMenus(exact).First(r=>r.Title=="仅复制");restore.Action(new ActionContext());await Task.Delay(600);last=GetClipboardSequenceNumber();
                Check(Clipboard.ContainsImage()&&Clipboard.GetImage().PixelWidth==1,"image restored to system clipboard");
                File.WriteAllText(output+".test-image",exact.IcoPath);
            }
        }finally{if(last!=0 && GetClipboardSequenceNumber()==last)await WithClipboard(()=>{if(old==null)Clipboard.Clear();else Clipboard.SetDataObject(old,true);});}
    }
}
