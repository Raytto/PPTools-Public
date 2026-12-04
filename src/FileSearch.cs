using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace PpTools {
internal static class FileSearch {
    const string Dll = "ppTools.Everything64.dll";
    static readonly object Gate = new object();
    [DllImport(Dll, CharSet=CharSet.Unicode, ExactSpelling=true)] static extern void Everything_SetSearchW(string text);
    [DllImport(Dll)] static extern void Everything_SetSort(uint sort);
    [DllImport(Dll)] static extern void Everything_SetMax(uint max);
    [DllImport(Dll)] static extern void Everything_SetRequestFlags(uint flags);
    [DllImport(Dll)] static extern bool Everything_QueryW(bool wait);
    [DllImport(Dll)] static extern uint Everything_GetNumResults();
    [DllImport(Dll)] static extern uint Everything_GetTotResults();
    [DllImport(Dll)] static extern bool Everything_IsFastSort(uint sortType);
    [DllImport(Dll)] static extern uint Everything_GetLastError();
    [DllImport(Dll, CharSet=CharSet.Unicode, ExactSpelling=true)] static extern uint Everything_GetResultFullPathNameW(uint i, StringBuilder dest, uint max);
    [DllImport(Dll)] static extern bool Everything_GetResultSize(uint i,out long size);
    [DllImport(Dll)] static extern bool Everything_GetResultDateCreated(uint i,out long date);
    [DllImport(Dll)] static extern bool Everything_GetResultDateRun(uint i,out long date);
    [DllImport(Dll, CharSet=CharSet.Unicode, ExactSpelling=true)] internal static extern uint Everything_IncRunCountFromFileNameW(string path);
    internal static readonly Dictionary<string,uint> Sorts = new Dictionary<string,uint>{{"最近使用",26},{"创建时间",12},{"文件大小",6},{"文件名",1}};
    internal static List<(string path,string detail)> Search(string query,string sort,CancellationToken token) {
        var list = new List<(string,string)>();
        lock(Gate) {
            token.ThrowIfCancellationRequested();
            var order=Sorts[sort];
            bool localMetadata=(order==12||order==6)&&!Everything_IsFastSort(order);
            Everything_SetSearchW(query); Everything_SetSort(localMetadata?1:order); Everything_SetMax(localMetadata?2001u:80u);
            Everything_SetRequestFlags(4u|(localMetadata?0u:order==6?16u:order==12?32u:order==26?2048u:0u));
            if(!Everything_QueryW(true)) throw new IOException("Everything 查询失败 ("+Everything_GetLastError()+")，请打开 Everything 客户端。");
            if(localMetadata&&Everything_GetTotResults()>2000)throw new IOException("此条件匹配超过 2000 项。请缩小搜索范围，或在 Everything 的索引设置中启用相应属性索引。");
            var sorted=new List<(string path,long key,string detail)>();
            var path=new StringBuilder(32768);
            for(uint i=0;i<Everything_GetNumResults();i++) {
                token.ThrowIfCancellationRequested();path.Clear();
                if(Everything_GetResultFullPathNameW(i,path,32768)==0)continue;
                if(localMetadata){
                    var full=path.ToString();long key=-1;string label="属性不可用";
                    try{
                        if(order==12){var when=File.GetCreationTimeUtc(full);key=when.Ticks;label=when.ToLocalTime().ToString("yyyy-MM-dd HH:mm");}
                        else if(File.Exists(full)){key=new FileInfo(full).Length;label=key.ToString("N0")+" B";}
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                    sorted.Add((full,key,label));continue;
                }
                string detail="";
                if(sort=="文件大小" && Everything_GetResultSize(i,out long size))detail=size.ToString("N0")+" B";
                if(sort=="创建时间" && Everything_GetResultDateCreated(i,out long created))detail=Date(created);
                if(sort=="最近使用")detail=Everything_GetResultDateRun(i,out long run)&&run>0?Date(run):"无启动记录";
                list.Add((path.ToString(),detail));
            }
            if(localMetadata)list.AddRange(sorted.OrderByDescending(f=>f.key).ThenBy(f=>f.path,StringComparer.OrdinalIgnoreCase).Take(80).Select(f=>(f.path,f.detail)));
        }
        return list;
    }
    static string Date(long date) => date>0?DateTime.FromFileTime(date).ToString("yyyy-MM-dd HH:mm"):"";
}}
