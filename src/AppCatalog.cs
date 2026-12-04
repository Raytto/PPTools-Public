using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace PpTools {
internal sealed class AppCatalog {
    internal sealed class Entry {
        internal string Name, Target, Alias;
        internal void Launch()=>Process.Start(new ProcessStartInfo(Target){UseShellExecute=true});
    }
    readonly object gate=new object();
    List<Entry> entries=new List<Entry>();
    DateTime refreshAfter;
    internal List<Entry> Match(string q){
        if(q.Length<2)return new List<Entry>();
        lock(gate){
            if(DateTime.UtcNow>=refreshAfter){
                var next=new List<Entry>();
                foreach(var location in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}){
                    string dir=Environment.GetFolderPath(location);if(!Directory.Exists(dir))continue;
                    var options=new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint};
                    foreach(string link in Directory.EnumerateFiles(dir,"*.lnk",options)){
                        var name=Path.GetFileNameWithoutExtension(link);
                        next.Add(new Entry{Name=name,Target=link,Alias=""});
                    }
                }
                var note=Path.Combine(Environment.SystemDirectory,"notepad.exe");
                if(File.Exists(note))next.Add(new Entry{Name="记事本",Alias="notepad",Target=note});
                entries=next.GroupBy(e=>e.Name,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
                refreshAfter=DateTime.UtcNow.AddMinutes(1);
            }
            return entries.Where(e=>e.Name.Contains(q,StringComparison.OrdinalIgnoreCase)||e.Alias.Equals(q,StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e=>e.Name.Equals(q,StringComparison.OrdinalIgnoreCase)||e.Alias.Equals(q,StringComparison.OrdinalIgnoreCase))
                .ThenBy(e=>e.Name.Length).ThenBy(e=>e.Name).Take(8).ToList();
        }
    }
}}
