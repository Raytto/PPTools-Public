using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace PpTools {
internal sealed class Clip {
    public string Path, Text;
    public DateTime Time;
    public bool Image => Text==null;
    public string Summary => Image ? "图片" : string.Join(" ", Text.Substring(0,Math.Min(140,Text.Length)).Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries));
}
internal sealed class ClipboardHistory : IDisposable {
    readonly string dir;
    readonly Func<int> retention;
    readonly Action<string,Exception> report;
    readonly ConcurrentDictionary<string,Clip> items=new ConcurrentDictionary<string,Clip>();
    readonly BlockingCollection<Action> work=new BlockingCollection<Action>();
    readonly Task worker;
    HwndSource source;
    DispatcherTimer timer;
    uint pending, skip;
    bool disposed;
    internal volatile bool CaptureEnabled=true;
    [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    // The keyboard INPUT union also contains MOUSEINPUT, which determines its native size.
    [StructLayout(LayoutKind.Explicit,Size=40)] struct Input {
        [FieldOffset(0)]public uint type; [FieldOffset(8)]public ushort vk; [FieldOffset(12)]public uint flags;
    }
    [DllImport("user32.dll")] static extern uint SendInput(uint count,Input[] inputs,int size);
    delegate void ForegroundCallback(IntPtr hook,uint evt,IntPtr window,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr mod,ForegroundCallback callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    ForegroundCallback callback;
    IntPtr hook,lastExternal;
    internal ClipboardHistory(string directory,Func<int> days,Action<string,Exception> log) {
        dir=directory;retention=days;report=log;Directory.CreateDirectory(dir);
        foreach(var p in Directory.EnumerateFiles(dir)){
            var ext=System.IO.Path.GetExtension(p);
            if(ext!=".png" && ext!=".txt")continue;
            items[p]=new Clip{Path=p,Time=File.GetLastWriteTimeUtc(p),Text=ext==".txt"?File.ReadAllText(p):null};
        }
        Purge();
        worker=Task.Run(()=>{foreach(var action in work.GetConsumingEnumerable())try{action();}catch(Exception e){report("剪贴板存储",e);}});
    }
    internal void Listen(){
        source=new HwndSource(new HwndSourceParameters("ppTools Clipboard"){ParentWindow=new IntPtr(-3),WindowStyle=0});
        source.AddHook(Message);
        if(!AddClipboardFormatListener(source.Handle))throw new InvalidOperationException("无法订阅剪贴板通知");
        callback=(h,e,w,o,c,t,m)=>Track(w);
        Track(GetForegroundWindow());hook=SetWinEventHook(3,3,IntPtr.Zero,callback,0,0,0);
        timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(5)};
        timer.Tick+=(a,b)=>SchedulePurge();timer.Start();
    }
    void Track(IntPtr w){if(w!=IntPtr.Zero){GetWindowThreadProcessId(w,out var pid);if(pid!=0 && pid!=(uint)Environment.ProcessId)lastExternal=w;}}
    IntPtr Message(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled){
        if(msg==0x031D){var seq=GetClipboardSequenceNumber();pending=seq;if(seq!=skip)source.Dispatcher.BeginInvoke(new Action(()=>Read(seq,0)));}
        return IntPtr.Zero;
    }
    static bool Excluded(IDataObject d){
        if(d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing",false))return true;
        var flag=d.GetData("CanIncludeInClipboardHistory",false);
        if(flag is MemoryStream ms && ms.Length>=4)return BitConverter.ToUInt32(ms.ToArray(),0)==0;
        if(flag is byte[] b && b.Length>=4)return BitConverter.ToUInt32(b,0)==0;
        return flag is int n && n==0;
    }
    async void Read(uint seq,int attempt){
        if(!CaptureEnabled||disposed||seq!=pending||seq==skip||seq!=GetClipboardSequenceNumber())return;
        try{
            var d=Clipboard.GetDataObject();if(d==null||Excluded(d))return;
            string text=d.GetDataPresent(DataFormats.UnicodeText)?d.GetData(DataFormats.UnicodeText) as string:null;
            BitmapSource img=null;byte[] png=null;
            if(d.GetDataPresent("PNG",false) && d.GetData("PNG",false) is MemoryStream ms)png=ms.ToArray();
            else if(d.GetDataPresent(DataFormats.Bitmap)) {img=Clipboard.GetImage();if(img!=null){img=img.Clone();img.Freeze();}}
            if(seq!=GetClipboardSequenceNumber())return;
            if(!string.IsNullOrEmpty(text))work.Add(()=>Store(Encoding.UTF8.GetBytes(text),text));
            if(png!=null && png.Length>0)work.Add(()=>Store(png,null));
            else if(img!=null)work.Add(()=>{var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using var s=new MemoryStream();enc.Save(s);Store(s.ToArray(),null);});
        }catch(ExternalException){if(attempt<5){await Task.Delay(40*(attempt+1));Read(seq,attempt+1);}}
        catch(Exception e){report("读取剪贴板",e);}
    }
    internal void Store(byte[] bytes,string text){
        string p=System.IO.Path.Combine(dir,Convert.ToHexString(SHA256.HashData(bytes))+(text==null?".png":".txt"));
        var now=DateTime.UtcNow;
        if(!File.Exists(p)){
            string tmp=p+".tmp";try{File.WriteAllBytes(tmp,bytes);File.Move(tmp,p,true);}finally{File.Delete(tmp);}
        }
        File.SetLastWriteTimeUtc(p,now);items[p]=new Clip{Path=p,Text=text,Time=now};
    }
    internal List<Clip> Search(string q,bool? image=null)=>items.Values.Where(i=>(image==null||i.Image==image) && i.Time>=DateTime.UtcNow.AddDays(-retention()) &&
        (string.IsNullOrWhiteSpace(q)||(i.Image?"图片":i.Text).Contains(q,StringComparison.OrdinalIgnoreCase)))
        .OrderByDescending(i=>i.Time).Take(80).ToList();
    internal void SchedulePurge(){if(!disposed)work.Add(Purge);}
    internal void Purge(){
        var cutoff=DateTime.UtcNow.AddDays(-retention());
        foreach(var item in items.Values.Where(i=>i.Time<cutoff)){
            File.Delete(item.Path);items.TryRemove(item.Path,out _);
        }
    }
    void WriteItem(Clip item){
        if(item.Image)ClipboardWriter.Image(source.Handle,File.ReadAllBytes(item.Path));
        else ClipboardWriter.Text(source.Handle,item.Text);
        skip=GetClipboardSequenceNumber();
    }
    internal async void Restore(Clip item,bool paste,Action hide,Action<string> notify){
        var target=lastExternal;
        for(int attempt=0;attempt<6;attempt++){
            try{
                WriteItem(item);
                if(paste && target!=IntPtr.Zero && IsWindow(target)){
                    GetWindowThreadProcessId(GetForegroundWindow(),out uint foregroundPid);
                    if(foregroundPid==(uint)Environment.ProcessId)SetForegroundWindow(target);
                }
                hide();if(paste)PasteTo(target,notify);return;
            }
            catch(ExternalException) when(attempt<5){await Task.Delay(50*(attempt+1));}
            catch(Exception e){report("恢复剪贴板",e);notify("剪贴板暂不可用，请重试");return;}
        }
    }
    static async void PasteTo(IntPtr target,Action<string> notify){
        await Task.Delay(100);
        var current=GetForegroundWindow();GetWindowThreadProcessId(current,out var pid);
        if(target==IntPtr.Zero||!IsWindow(target)||(current!=target && pid!=(uint)Environment.ProcessId && current!=IntPtr.Zero)){
            notify("已复制，请在目标窗口按 Ctrl+V");return;}
        if(current!=target)SetForegroundWindow(target);
        for(int n=0;n<20 && (GetAsyncKeyState(13)<0||GetAsyncKeyState(18)<0||GetAsyncKeyState(16)<0||GetAsyncKeyState(17)<0);n++)await Task.Delay(20);
        if(GetForegroundWindow()!=target || GetAsyncKeyState(18)<0 || GetAsyncKeyState(17)<0 || GetAsyncKeyState(16)<0){notify("已复制，请手动粘贴");return;}
        var seq=new[]{new Input{type=1,vk=17},new Input{type=1,vk=86},new Input{type=1,vk=86,flags=2},new Input{type=1,vk=17,flags=2}};
        if(SendInput(4,seq,40)!=4)notify("已复制，目标窗口需要手动粘贴");
    }
    public void Dispose(){
        disposed=true;timer?.Stop();if(hook!=IntPtr.Zero)UnhookWinEvent(hook);
        if(source!=null){RemoveClipboardFormatListener(source.Handle);source.Dispose();}
        work.CompleteAdding();worker.Wait(TimeSpan.FromSeconds(2));
    }
}}
