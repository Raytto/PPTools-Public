using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PpTools {
internal sealed class Bookmark {
    public string Title, Url, Folder, Browser, Profile;
    static readonly Dictionary<string,string> executables=new[]{"Chrome","Edge"}.ToDictionary(browser=>browser,browser=>{
        var rel=browser=="Chrome"?@"Google\Chrome\Application\chrome.exe":@"Microsoft\Edge\Application\msedge.exe";
        return new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}.Select(p=>Path.Combine(p,rel)).FirstOrDefault(File.Exists);
    });
    public string Executable=>executables[Browser];
    public void Open() {
        var exe=Executable;
        if(exe==null)throw new IOException("找不到 "+Browser);
        if(!Uri.TryCreate(Url,UriKind.Absolute,out var u) || !new[]{"https","http","file","chrome","edge"}.Contains(u.Scheme))throw new IOException("无法打开该类型的书签");
        var start=new ProcessStartInfo(exe){UseShellExecute=false};start.ArgumentList.Add("--profile-directory="+Profile);start.ArgumentList.Add(Url);Process.Start(start);
    }
}
internal sealed class Bookmarks {
    readonly Dictionary<string,(DateTime stamp,List<Bookmark> entries)> cache=new Dictionary<string,(DateTime,List<Bookmark>)>();
    public List<Bookmark> Read() {
        var all=new List<Bookmark>();var local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        lock(cache)foreach(var source in new[]{("Chrome",@"Google\Chrome\User Data"),("Edge",@"Microsoft\Edge\User Data")}) {
            var root=Path.Combine(local,source.Item2);if(!Directory.Exists(root))continue;
            foreach(var dir in Directory.EnumerateDirectories(root)) {
                var profile=Path.GetFileName(dir);if(profile!="Default"&&!profile.StartsWith("Profile "))continue;
                foreach(var filename in new[]{"Bookmarks","AccountBookmarks"}) {
                    var p=Path.Combine(dir,filename);if(!File.Exists(p))continue;
                    var stamp=File.GetLastWriteTimeUtc(p);
                    if(!cache.TryGetValue(p,out var saved)||saved.stamp!=stamp) {
                        try {
                            using var stream=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
                            using var doc=JsonDocument.Parse(stream);var entries=new List<Bookmark>();
                            foreach(var r in doc.RootElement.GetProperty("roots").EnumerateObject()) Walk(r.Value,"",source.Item1,profile,entries);
                            saved=(stamp,entries);cache[p]=saved;
                        } catch(IOException) {} catch(JsonException) {}
                    }
                    if(saved.entries!=null)all.AddRange(saved.entries);
                }
            }
        }
        return all.GroupBy(b=>(b.Browser,b.Profile,b.Url,b.Title,b.Folder)).Select(g=>g.First()).ToList();
    }
    static void Walk(JsonElement node,string folder,string browser,string profile,List<Bookmark> list) {
        if(node.ValueKind!=JsonValueKind.Object)return;
        string name=node.TryGetProperty("name",out var title)?title.GetString():"";
        if(node.TryGetProperty("url",out var url))list.Add(new Bookmark{Title=name,Url=url.GetString(),Folder=folder,Browser=browser,Profile=profile});
        if(node.TryGetProperty("children",out var children))foreach(var c in children.EnumerateArray())Walk(c,folder.Length==0?name:folder+" / "+name,browser,profile,list);
    }
}}
