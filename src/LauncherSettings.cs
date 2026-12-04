using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace PpTools {
internal sealed class WebLink {
    public string Keyword { get; set; } = "";
    public string Url { get; set; } = "";
    public string SearchUrl { get; set; } = "";
    public string Browser { get; set; } = "default";
    public bool Enabled { get; set; } = true;

    internal string Address(string query) {
        string template = query.Length > 0 && !string.IsNullOrEmpty(SearchUrl) ? SearchUrl : Url;
        string target = template.Replace("{query}", Uri.EscapeDataString(query));
        if (!Valid(target)) throw new InvalidDataException("请输入完整的 http 或 https 网址");
        return target;
    }
    internal static bool Valid(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        (uri.Scheme == "https" || uri.Scheme == "http") && uri.Host.Length > 0;
    internal void Open(string query) {
        string url = Address(query);
        if (Browser == "chrome" && new Bookmark { Browser = "Chrome" }.Executable is string exe) {
            var start = new ProcessStartInfo(exe); start.ArgumentList.Add(url); Process.Start(start);
        } else Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }
}

internal sealed class LauncherSettings {
    internal static readonly Dictionary<string,string> Tools = new() {
        ["web"]="网页快开", ["bookmark"]="浏览器书签", ["find"]="Everything 文件搜索",
        ["clip"]="剪贴板历史", ["calc"]="计算器", ["apps"]="ppTools 应用快开"
    };
    public List<WebLink> Links { get; set; } = new();
    public List<string> Disabled { get; set; } = new();
    internal bool On(string key) => !Disabled.Contains(key);
    internal LauncherSettings Clone() => JsonSerializer.Deserialize<LauncherSettings>(JsonSerializer.Serialize(this));
    internal static LauncherSettings Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(path)) ?? throw new InvalidDataException("管理配置为空") : new();
    internal void Save(string path) {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in Links) {
            item.Keyword = (item.Keyword ?? "").Trim();
            item.Url = (item.Url ?? "").Trim(); item.SearchUrl = (item.SearchUrl ?? "").Trim();
            if (item.Keyword.Length == 0 || !names.Add(item.Keyword)) throw new InvalidDataException("关键词不能为空或重复：" + item.Keyword);
            if (new[]{"pptools","管理","设置","bookmark","find","dp","clip","calc"}.Contains(item.Keyword, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("此关键词已由 ppTools 使用：" + item.Keyword);
            if (!WebLink.Valid(item.Url) || item.SearchUrl.Length > 0 && !WebLink.Valid(item.SearchUrl))
                throw new InvalidDataException(item.Keyword + " 的网址需要以 http:// 或 https:// 开头");
        }
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(this,new JsonSerializerOptions { WriteIndented=true }));
        File.Move(path + ".tmp",path,true);
    }
}
}