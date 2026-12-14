using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Flow.Launcher.Plugin;

namespace PpTools {
public sealed class Main : IAsyncPlugin,IContextMenu,IDisposable {
    PluginInitContext ctx; readonly Bookmarks bookmarks=new Bookmarks();
    readonly AppCatalog apps=new AppCatalog();
    ClipboardHistory history; Worksheet worksheet;
    QueryBindingRepair queryBindingRepair;
    SpaceCompletion spaceCompletion;
    LauncherFrame launcherFrame;
    volatile LauncherSettings config = new();
    Manager manager;
    ClipPanel clips;
    string ConfigPath => Path.Combine(data,"launcher.json");
    readonly string data=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ppTools","Data");
    readonly object prefsLock=new object();
    volatile int days=7; volatile string sort="最近使用";
    const string Icon="icon.png";
    public async Task InitAsync(PluginInitContext context){
        ctx=context;Directory.CreateDirectory(data);
        string dir=context.CurrentPluginMetadata.PluginDirectory;
        NativeLibrary.SetDllImportResolver(typeof(Main).Assembly,(n,a,s)=>n=="ppTools.Everything64.dll"?NativeLibrary.Load(Path.Combine(dir,n)):IntPtr.Zero);
        var file=Path.Combine(data,"settings.json");
        if(File.Exists(file))try{using var doc=JsonDocument.Parse(File.ReadAllText(file));var root=doc.RootElement;
            if(root.TryGetProperty("days",out var n))days=Math.Clamp(n.GetInt32(),1,3650);
            if(root.TryGetProperty("sort",out var v)&&FileSearch.Sorts.ContainsKey(v.GetString()))sort=v.GetString();
        }catch(Exception e){Log("偏好读取失败",e);}
        config=LauncherSettings.Load(ConfigPath);
        history=new ClipboardHistory(Path.Combine(data,"Clipboard"),()=>days,Log);
        await Application.Current.Dispatcher.InvokeAsync(()=>{
            history.CaptureEnabled=config.On("clip"); history.Listen();
            queryBindingRepair = new QueryBindingRepair(Application.Current);
            spaceCompletion = new SpaceCompletion(context);
            launcherFrame = new LauncherFrame(OpenSettings,LoadContextMenus,()=>ctx.API.HideMainWindow());
        });
    }
    void Log(string message,Exception e)=>ctx.API.LogException("ppTools",message,e);
    void Save(string order,int? retention){
        lock(prefsLock){
            var nextSort=order??sort;int nextDays=retention??days;string path=Path.Combine(data,"settings.json");
            File.WriteAllText(path+".tmp",JsonSerializer.Serialize(new{days=nextDays,sort=nextSort}));File.Move(path+".tmp",path,true);
            sort=nextSort;days=nextDays;
        }
        if(retention.HasValue)history.SchedulePurge();
    }
    Result Item(string title,string sub,Func<bool> act,int score=2000,object payload=null){
        return new Result{Title=title,SubTitle=sub,IcoPath=Icon,Score=score,ContextData=payload,Action=_=>{
            try{return Application.Current.Dispatcher.Invoke(act);}catch(Exception e){Log("执行失败",e);ctx.API.ShowMsgError("ppTools",e.Message);return false;}
        }};
    }
    bool Go(string q){ctx.API.ChangeQuery(q,true);return false;}
    Result Entry(string name,string description,string query){
        var r=Item(name,description,()=>Go(query+" "),100000);r.AutoCompleteText=query+" ";return r;
    }
    Result Calc()=>Item("计算器","多行算式与常用函数 · Ctrl+C 复制当前行结果",()=>{
        ctx.API.HideMainWindow();if(worksheet==null){worksheet=new Worksheet();worksheet.Closed+=(a,b)=>worksheet=null;}
        worksheet.Show();worksheet.Activate();return false;
    },100000);
    void OpenSettings(Button anchor){
        var query=(Application.Current.MainWindow.FindName("QueryTextBox") as TextBox)?.Text ?? "";
        var key=query.TrimStart().Split(' ')[0];
        if(!key.Equals("find",StringComparison.OrdinalIgnoreCase) && !key.Equals("dp",StringComparison.OrdinalIgnoreCase)){
            OpenManager();return;
        }
        var sorting=new MenuItem{Header="排序方式"};
        foreach(var field in FileSearch.Sorts.Keys)
            sorting.Items.Add(SettingsGear.Choice(field,field==sort,()=>{Save(field,null);ctx.API.ReQuery();ctx.API.FocusQueryTextBox();}));
        var manage=new MenuItem{Header="插件管理…"};
        manage.Click+=(s,e)=>{OpenManager();manager.ShowPlugins();};
        SettingsGear.Show(anchor,sorting,new Separator(),manage);
    }
    bool OpenManager(){
        ctx.API.HideMainWindow();
        if(manager==null){
            manager=new Manager(config,next=>{
                next.Save(ConfigPath);config=next;history.CaptureEnabled=next.On("clip");
                if(!next.On("clip"))clips?.Close();
                if(!next.On("calc"))worksheet?.Close();
            });
            manager.Closed+=(s,e)=>manager=null;
        }
        manager.Show();manager.Activate();return false;
    }
    bool OpenClips(string search){
        ctx.API.HideMainWindow();
        if(clips==null){
            clips=new ClipPanel(history,(item,paste)=>history.Restore(item,paste,()=>clips?.Close(),m=>ctx.API.ShowMsg("ppTools",m)));
            clips.Closed+=(s,e)=>clips=null;
        }
        clips.Show();clips.Activate();clips.Start(search);return false;
    }
    public Task<List<Result>> QueryAsync(Query q,CancellationToken token)=>Task.Run(()=>{
        var raw=q.OriginalQuery??q.TrimmedQuery??"";int space=raw.IndexOf(' ');var key=(space<0?raw:raw.Substring(0,space)).ToLowerInvariant();
        string text=space<0?"":raw.Substring(space+1).Trim();
        try{
            var prefs=config;
            if(prefs.On("find") && space>=0 && (key=="find"||key=="dp"))return Find(text,token);
            if(prefs.On("bookmark") && space>=0 && key=="bookmark")return Marks(text);
            if(prefs.On("clip") && space>=0 && key=="clip")return Clips(text);
            var r=new List<Result>();if(key.Length==0)return r;
            string term=raw.Trim();
            if("pptools".StartsWith(term,StringComparison.OrdinalIgnoreCase)||term=="管理"||term=="设置")
                r.Add(Item("ppTools 管理","管理网页关键词和插件",OpenManager,110000));
            if(prefs.On("web"))foreach(var link in prefs.Links.Where(l=>l.Enabled)){
                bool exact=link.Keyword.Equals(term,StringComparison.OrdinalIgnoreCase);
                bool withQuery=term.StartsWith(link.Keyword+" ",StringComparison.OrdinalIgnoreCase) &&
                    (!string.IsNullOrEmpty(link.SearchUrl)||link.Url.Contains("{query}"));
                if(!exact&&!withQuery&&!link.Keyword.StartsWith(term,StringComparison.OrdinalIgnoreCase))continue;
                string arg=withQuery?term.Substring(link.Keyword.Length).Trim():"";
                r.Add(Item(link.Keyword,"网页快开 · "+new Uri(link.Address(arg)).Host,()=>{link.Open(arg);return true;},exact||withQuery?120000:5000));
            }
            if(prefs.On("bookmark") && ("bookmark".StartsWith(key)||key=="书签"))r.Add(Entry("bookmark","搜索 Chrome 和 Edge 收藏", "bookmark"));
            if(prefs.On("find") && ("find".StartsWith(key)||key=="dp"||key=="文件"))r.Add(Entry("Find · Everything","搜索文件和文件夹","find"));
            if(prefs.On("clip") && ("clipboard".StartsWith(key)||key=="剪贴板")){
                var row=Item("Clipboard · 剪贴板","回车打开历史面板 · 空格继续搜索",()=>OpenClips(""),100000);
                row.AutoCompleteText="clip ";r.Add(row);
            }
            if(prefs.On("calc") && ("calc".StartsWith(key)||key=="计算器"))r.Add(Calc());
            if(prefs.On("apps") && r.Count==0)foreach(var app in apps.Match(raw.Trim())){
                var exact=app.Name.Equals(raw.Trim(),StringComparison.OrdinalIgnoreCase)||app.Alias.Equals(raw.Trim(),StringComparison.OrdinalIgnoreCase);
                r.Add(Item(app.Name,"应用 · "+app.Target,()=>{app.Launch();return true;},exact?1600:65));
            }
            return r;
        }catch(OperationCanceledException){throw;}catch(Exception e){Log("查询失败",e);return new List<Result>{Item("ppTools · 查询失败",e.Message,()=>false)};}
    },token);
    List<Result> Find(string text,CancellationToken token){
        var r=new List<Result>();
        if(text.StartsWith("排序",StringComparison.OrdinalIgnoreCase)){
            foreach(var s in FileSearch.Sorts.Keys)r.Add(Item((sort==s?"✓ ":"")+s,"选择后按此顺序显示",()=>{Save(s,null);return Go("find ");}));return r;
        }
        if(text.Length==0){
            r.Add(Item("搜索文件和文件夹","在 Find 后输入文件名或 Everything 搜索条件",()=>Go("find "),100001));
            r.Add(Item("排序 · "+sort,"Enter 切换最近使用、创建时间、文件大小或文件名",()=>Go("find 排序"),100000));
            return r;
        }
        int score=90000;
        foreach(var f in FileSearch.Search(text,sort,token)){
            var p=f.path;
            var file=new FileHit(p);
            var row=Item(Path.GetFileName(p) is string name && name.Length>0?name:p,(f.detail.Length>0?f.detail+" · ":"")+p,
                file.Open,score-=100,file);
            row.IcoPath=p;r.Add(row);
        }
        return r;
    }
    List<Result> Marks(string text){
        var words=text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
        return bookmarks.Read().Where(b=>words.All(w=>(b.Title+" "+b.Url+" "+b.Folder).Contains(w,StringComparison.OrdinalIgnoreCase)))
           .OrderByDescending(b=>text.Length>0 && b.Title.StartsWith(text,StringComparison.OrdinalIgnoreCase)).ThenBy(b=>b.Title)
           .Take(100).Select((b,i)=>{
                var r=Item(string.IsNullOrEmpty(b.Title)?b.Url:b.Title,b.Browser+" · "+b.Folder+" · "+b.Url,()=>{b.Open();return true;},90000-i*100,b);
                r.IcoPath=b.Executable??Icon;return r;
           }).ToList();
    }
    List<Result> Clips(string text){
        var r=new List<Result>();
        if(text.StartsWith("保留 ",StringComparison.Ordinal) && int.TryParse(text.Substring(3),out int d) && d>=1&&d<=3650){
            r.Add(Item("保存 "+d+" 天","回车保存；超过此期限的记录将过期",()=>{Save(null,d);return Go("clip ");}));return r;
        }
        if(text.Length==0)r.Add(Item("打开剪贴板面板","按类型浏览、查看原文或图片",()=>OpenClips(""),100000));
        if(text.Length==0)r.Add(Item("保存期限 · "+days+" 天","输入 clip 保留 14 可改为 14 天",()=>Go("clip 保留 "),100));
        int score=90000;
        foreach(var c in history.Search(text)){
            var title=c.Image?"图片":string.Join(" ",c.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries));
            if(title.Length>160)title=title.Substring(0,160)+"…";
            var row=Item(title,c.Time.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss")+" · 回车粘贴，右键可仅复制",()=>Restore(c,true),score-=100,c);
            if(c.Image)row.IcoPath=c.Path;r.Add(row);
        }return r;
    }
    bool Restore(Clip c,bool paste){history.Restore(c,paste,()=>ctx.API.HideMainWindow(),m=>ctx.API.ShowMsg("ppTools",m));return false;}
    public List<Result> LoadContextMenus(Result r){
        var menu=new List<Result>();
        if(r.ContextData is Clip c)menu.Add(Item("仅复制","写入系统剪贴板",()=>Restore(c,false)));
        if(r.ContextData is Bookmark b)menu.Add(Item("复制 Markdown 链接",b.Title,()=>{Clipboard.SetText("["+b.Title.Replace("]","\\]")+"](<"+b.Url.Replace(">","%3E")+">)");return true;}));
        if(r.ContextData is FileHit file){
            menu.Add(Item("立即打开",file.Path,file.Open));
            menu.Add(Item("打开所在文件夹",file.Path,file.Reveal));
            if(!Directory.Exists(file.Path))menu.Add(Item("打开方式…","选择用于打开此文件的应用",file.OpenWith));
            menu.Add(Item("属性",file.Path,file.Properties));
        }
        return menu;
    }
    public void Dispose(){if(Application.Current!=null && !Application.Current.Dispatcher.HasShutdownStarted)Application.Current.Dispatcher.Invoke(()=>{
        manager?.Close();clips?.Close();worksheet?.Close();launcherFrame?.Dispose();spaceCompletion?.Dispose();queryBindingRepair?.Dispose();
        history?.Dispose();
    });}
}}
