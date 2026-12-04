using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("ppTools")]
[assembly: AssemblyProduct("ppTools")]
[assembly: AssemblyDescription("ppTools 个人桌面启动器")]
[assembly: AssemblyVersion("0.1.0.0")]
[assembly: AssemblyFileVersion("0.1.0.0")]

internal static class Program {
    [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
    static Process FindHost(string root){
        foreach(var process in Process.GetProcessesByName("Flow.Launcher")){
            try{if(process.MainModule.FileName.StartsWith(Path.Combine(root,"app-"),StringComparison.OrdinalIgnoreCase))return process;}
            catch(System.ComponentModel.Win32Exception){}catch(InvalidOperationException){}
            process.Dispose();
        }
        return null;
    }
    static void Open(string exe){Process.Start(new ProcessStartInfo(exe){WorkingDirectory=Path.GetDirectoryName(exe),UseShellExecute=false});}
    [STAThread] static void Main(string[] args){
        bool background=Array.Exists(args,arg=>arg=="--background");
        var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Flow","FlowLauncher");
        var bootstrap=Path.Combine(root,"Flow.Launcher.exe");
        try{
            if(!File.Exists(bootstrap))throw new FileNotFoundException("找不到 Flow Launcher。请检查 ppTools 安装目录。");
            var host=FindHost(root);
            if(host==null){
                Open(bootstrap);if(background)return;
                for(int i=0;i<50;i++){Thread.Sleep(150);host=FindHost(root);if(host!=null)break;}
                if(host!=null){try{host.WaitForInputIdle(4500);}catch(InvalidOperationException){}}
            }
            if(!background){if(host!=null)AllowSetForegroundWindow(host.Id);Open(bootstrap);}
        }catch(Exception ex){if(!background)MessageBox.Show(ex.Message,"ppTools",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
