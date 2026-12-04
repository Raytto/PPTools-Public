using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media.Imaging;

namespace PpTools {
internal static class ClipboardWriter {
    [DllImport("user32.dll",SetLastError=true)]static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")]static extern bool CloseClipboard();
    [DllImport("user32.dll",SetLastError=true)]static extern bool EmptyClipboard();
    [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetClipboardData(uint format,IntPtr memory);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern uint RegisterClipboardFormat(string name);
    [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr GlobalAlloc(uint flags,UIntPtr size);
    [DllImport("kernel32.dll",SetLastError=true)]static extern IntPtr GlobalLock(IntPtr memory);
    [DllImport("kernel32.dll")]static extern bool GlobalUnlock(IntPtr memory);
    [DllImport("kernel32.dll")]static extern IntPtr GlobalFree(IntPtr memory);
    internal static void Text(IntPtr owner,string value)=>Write(owner,(13u,Encoding.Unicode.GetBytes(value+"\0")));
    internal static void Image(IntPtr owner,byte[] png){
        using var input=new MemoryStream(png);
        var frame=BitmapFrame.Create(input,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
        using var bmp=new MemoryStream();var encoder=new BmpBitmapEncoder();encoder.Frames.Add(frame);encoder.Save(bmp);
        var dib=bmp.ToArray().AsSpan(14).ToArray();
        Write(owner,(8u,dib),(RegisterClipboardFormat("PNG"),png));
    }
    static void Write(IntPtr owner,params (uint format,byte[] bytes)[] data){
        var handles=new IntPtr[data.Length];bool opened=false;
        try{
            for(int i=0;i<data.Length;i++){
                handles[i]=GlobalAlloc(2,(UIntPtr)(uint)data[i].bytes.Length);
                if(handles[i]==IntPtr.Zero)throw new OutOfMemoryException();
                var ptr=GlobalLock(handles[i]);if(ptr==IntPtr.Zero)throw new Win32Exception();
                try{Marshal.Copy(data[i].bytes,0,ptr,data[i].bytes.Length);}finally{GlobalUnlock(handles[i]);}
            }
            opened=OpenClipboard(owner);if(!opened)throw new ExternalException("系统剪贴板正在被占用");
            if(!EmptyClipboard())throw new Win32Exception();
            for(int i=0;i<data.Length;i++){
                if(SetClipboardData(data[i].format,handles[i])==IntPtr.Zero)throw new Win32Exception();
                handles[i]=IntPtr.Zero; // Windows owns successfully published memory.
            }
        }finally{if(opened)CloseClipboard();foreach(var h in handles)if(h!=IntPtr.Zero)GlobalFree(h);}
    }
}}
