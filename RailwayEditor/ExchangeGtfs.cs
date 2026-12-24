using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace RailwayEditor;
internal static partial class Exchange
{
    const string Repo="wensimehrp/chinese-railway-gtfs";
    const long ZipLimit=256L*1024*1024;
    sealed record Asset(string Tag,string Name,string Url,long Size);
    static readonly HttpClient Client = new() { Timeout=TimeSpan.FromMinutes(3), MaxResponseContentBufferSize=ZipLimit };
    static async Task<byte[]> Get(string url)
    {
        for(int attempt=0;;attempt++) {
            using var request=new HttpRequestMessage(HttpMethod.Get,url);
            request.Headers.UserAgent.ParseAdd("RailwayEditor/1.0");
            try {
                using var result=await Client.SendAsync(request);
                bool limited=result.Headers.RetryAfter!=null || (result.Headers.TryGetValues("X-RateLimit-Remaining",out var remaining) && remaining.Contains("0"));
                if(attempt!=0 || (int)result.StatusCode is <500 or >599 || limited) {
                    result.EnsureSuccessStatusCode();
                    return await result.Content.ReadAsByteArrayAsync();
                }
            } catch(HttpRequestException ex) when(attempt==0 && ex.StatusCode==null && ex.HttpRequestError is HttpRequestError.ConnectionError or HttpRequestError.ResponseEnded) { }
            catch(TaskCanceledException ex) when(attempt==0 && ex.InnerException is TimeoutException) { }
            await Task.Delay(800);
        }
    }
    static bool AlreadyDownloaded(string date,string version)
    {
        foreach(string path in Directory.EnumerateFiles(Store.Folder("data/downloaded"),"*.db")) {
            try {
                using var old=Store.Open(path); using var cmd=old.CreateCommand();
                cmd.CommandText="select 1 from meta where date=$day and version=$version limit 1";
                cmd.Parameters.AddWithValue("$day",date); cmd.Parameters.AddWithValue("$version",version);
                if(cmd.ExecuteScalar()!=null) return true;
            } catch(SqliteException) { /* 不兼容的旧元信息或文件，交由数据包管理器检查。 */ }
        }
        return false;
    }
    static async Task<Asset?> SelectRelease()
    {
        const int limit=30; int page=1;
        while(true) {
            var data=await Get($"https://api.github.com/repos/{Repo}/releases?per_page={limit}&page={page}");
            using var doc=JsonDocument.Parse(data); var assets=new List<Asset>();
            foreach(var release in doc.RootElement.EnumerateArray()) {
                if(release.GetProperty("draft").GetBoolean()) continue;
                var tag=release.GetProperty("tag_name").GetString()!;
                foreach(var asset in release.GetProperty("assets").EnumerateArray()) {
                    var name=asset.GetProperty("name").GetString()!; var url=asset.GetProperty("browser_download_url").GetString()!;
                    if(name.EndsWith(".zip",StringComparison.OrdinalIgnoreCase) && url.StartsWith($"https://github.com/{Repo}/releases/download/",StringComparison.OrdinalIgnoreCase))
                        assets.Add(new(tag,name,url,asset.GetProperty("size").GetInt64()));
                }
            }
            var options=assets.Select(a=>$"{a.Tag}   ·   {a.Name}   ·   {a.Size/1048576d:N2} MiB").ToList();
            if(doc.RootElement.GetArrayLength()==limit) options.Add("查看更早版本 →");
            if(options.Count==0) {MessageBox.Show("没有更多可用的 ZIP 附件。", "GitHub 版本");return null;}
            int i=Choose("GitHub 版本 · 第 "+page+" 页",Repo+"\n选择发布附件。下载及转换不会修改或合并已有数据包。",options);
            if(i<0)return null;
            if(i<assets.Count)return assets[i];
            page++;
        }
    }
    static IEnumerable<Record> Feed(ZipArchive archive,string file,string fields,bool optional=false)
    {
        var matches=archive.Entries.Where(e=>e.Name.Equals(file,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(matches.Length==0 && optional) yield break;
        if(matches.Length!=1) throw new InvalidDataException($"GTFS 中需要一份 {file}，实际找到 {matches.Length} 份");
        if(matches[0].Length>ZipLimit) throw new InvalidDataException(file+" 解压后超过 256 MiB");
        using var source=matches[0].Open();
        foreach(var row in Parse(source,file,fields)) yield return row;
    }
    static Dictionary<string,HashSet<string>> Calendar(ZipArchive archive)
    {
        var result=new Dictionary<string,HashSet<string>>();
        foreach(var row in Feed(archive,"calendar_dates.txt","date,service_id,exception_type")) {
            var f=row.Fields;
            if(!DateOnly.TryParseExact(f[0],"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _)) throw row.Error("日期须为 yyyyMMdd");
            if(f[2]=="2") continue;
            if(f[2]!="1") throw row.Error("无效的例外类型");
            if(!result.TryGetValue(f[0],out var set))result.Add(f[0],set=[]);
            set.Add(f[1]);
        }
        if(result.Count==0)throw new InvalidDataException("calendar_dates.txt 未提供可用开行日期。请导入中国铁路 GTFS 快照。");
        return result;
    }
    static int Clock(string text, int previous, Record source)
    {
        var parts=text.Split(':');
        if(parts.Length!=3 || !int.TryParse(parts[0],out var hour) || hour<0 || !int.TryParse(parts[1],out var min) || min is <0 or >=60 || !int.TryParse(parts[2],out var sec) || sec is <0 or >=60)
            throw source.Error("无效 GTFS 时间："+text);
        long value=hour*60L+min;
        if(value<previous) value+=(previous-value+1439)/1440*1440;
        return checked((int)value);
    }
    static int Sequence(Record row,string s) => int.TryParse(s,out var i) && i>=0 ? i : throw row.Error("无效站序："+s);
    static string NormalizeCode(string code)=>code switch {"HAI"=>"ENH","UUH/"=>"UUH",_=>code};
    sealed record Service(string Id,string Label,string Initial);
    sealed record Call(int Seq,string Code,int? Arr,int? Dep,string Number);
    static int ConvertFeed(SqliteConnection db,ZipArchive archive,HashSet<string> active,string date,string origin)
    {
        if(Store.Value(db,"select count(*) from trip")!="0" || Store.Value(db,"select count(*) from stop")!="0")
            throw new InvalidOperationException("仅允许将 GTFS 转入独立的空车次工作副本。");
        var catalog=Query(db,"select code,name from station").ToDictionary(r=>r[0],r=>r[1]);
        var stops=Feed(archive,"stops.txt","stop_id,stop_name").ToDictionary(r=>r.Fields[0],r=>r.Fields[1]);
        var labels=Feed(archive,"routes.txt","route_id,route_short_name",true).ToDictionary(r=>r.Fields[0],r=>r.Fields[1]);
        var services=new List<Service>(); var ids=new HashSet<string>();
        foreach(var row in Feed(archive,"trips.txt","trip_id,service_id,route_id,trip_short_name?")) {
            var f=row.Fields; if(!active.Contains(f[1])) continue;
            var label=labels.GetValueOrDefault(f[2]); if(string.IsNullOrWhiteSpace(label))label=f[3];
            if(string.IsNullOrWhiteSpace(label) || f[0]=="") throw row.Error("缺少车次或运行编号");
            services.Add(new(f[0],label,f[3])); ids.Add(f[0]);
        }
        if(services.Count==0) throw new InvalidDataException("该日没有运行车次。");
        var changes=new Dictionary<(string,int),string>();
        foreach(var r in Feed(archive,"train_numbers.txt","trip_id,start_sequence,train_number",true)) {
            var f=r.Fields; if(ids.Contains(f[0])) changes.Add((f[0],Sequence(r,f[1])),f[2]);
        }
        var grouped=new Dictionary<string,SortedDictionary<int,Record>>(); var missing=new SortedSet<string>();
        foreach(var r in Feed(archive,"stop_times.txt","trip_id,stop_sequence,stop_id,arrival_time,departure_time")) {
            var f=r.Fields; if(!ids.Contains(f[0])) continue;
            string code=NormalizeCode(f[2]);
            if(!stops.TryGetValue(f[2],out var name) || !catalog.TryGetValue(code,out var expected) || expected!=name)
                missing.Add($"{f[2]} {name ?? "未列入 stops.txt"}（基础库：{catalog.GetValueOrDefault(code,"缺失")}）");
            if(!grouped.TryGetValue(f[0],out var list)) grouped.Add(f[0],list=new());
            if(!list.TryAdd(Sequence(r,f[1]),r)) throw r.Error("重复站序："+f[0]);
        }
        if(missing.Count>0)throw new InvalidDataException($"有 {missing.Count} 座车站需核对，已停止转换。请先核对基础资料，不会自动猜测归属。\n"+string.Join("\n",missing.Take(20)));
        using var tx=db.BeginTransaction();
        using var meta=new Writer(db,tx,"update meta set title=$0,author=$1,version=$2,description=$3,date=$4",5);
        var github=origin.StartsWith("GitHub ");
        string credit=github ? $"中国铁路时刻表 GTFS · {Repo} · https://github.com/{Repo}/releases · CC BY 4.0 https://creativecommons.org/licenses/by/4.0/ · 已按日期筛选、映射站码、处理跨日与换号、去重并转为 SQLite。非上游原版。许可及免责：https://github.com/{Repo}/blob/main/LICENSE" : "本地 ZIP 转换；分享前请补充数据来源、许可和改动说明。";
        meta.Add("中国铁路 GTFS · "+date,github?Repo:"本地导入",origin,credit,date);
        using var trip=new Writer(db,tx,"insert into trip(id,numbers,kind) values($0,$1,$2)",3);
        using var stop=new Writer(db,tx,"insert into stop(id,seq,code,arr,dep,number) values($0,$1,$2,$3,$4,$5)",6);
        var byNumber=new Dictionary<string,List<Call[]>>(); var used=new HashSet<string>();
        foreach(var service in services) {
            if(!grouped.TryGetValue(service.Id,out var list) || list.Count<2)throw new InvalidDataException(service.Label+" 不足两站");
            int previous=0,index=0;
            string current=list.Keys.Any(seq=>changes.ContainsKey((service.Id,seq))) ? (service.Initial==""?service.Label.Split('/')[0]:service.Initial) : service.Label;
            var calls=new Call[list.Count];
            foreach(var (seq,r) in list) {
                var f=r.Fields;
                int? arr=index==0?null:Clock(f[3],previous,r);
                int? dep=index==list.Count-1?null:Clock(f[4],arr??previous,r);
                previous=dep??arr!.Value; current=changes.GetValueOrDefault((service.Id,seq),current);
                calls[index]=new(index,NormalizeCode(f[2]),arr,dep,current); index++;
            }
            var number=string.Join('/',calls.SelectMany(c=>c.Number.Split('/')).Distinct());
            if(string.IsNullOrWhiteSpace(number))throw new InvalidDataException("缺少车次号："+service.Id);
            if(!byNumber.TryGetValue(number,out var others)) byNumber.Add(number,others=[]);
            if(others.Any(old=>old.SequenceEqual(calls))) continue;
            others.Add(calls);
            string key=service.Id; int suffix=1;
            while(!used.Add(key))key=service.Id+"@"+number+"-"+suffix++;
            trip.Add(key,number,number[..1]);
            foreach(var c in calls) stop.Add(key,c.Seq,c.Code,c.Arr,c.Dep,c.Number);
        }
        tx.Commit(); Store.RequireValid(db); return used.Count;
    }
    internal static async Task<bool> Gtfs(SqliteConnection db)
    {
        int mode=Choose("创建独立 GTFS 数据包","支持中国铁路 GTFS（含 calendar_dates.txt）。仅选择 GitHub 才联网，不访问 12306；不合并任何玩家数据。",
            ["选择本地 GTFS ZIP · 离线转换", "检查 GitHub 发布版本 · 联网获取列表"]);
        if(mode<0)return false;
        Stream content; string origin;
        if(mode==0) {
            var dlg=new OpenFileDialog {Title="选择中国铁路 GTFS",Filter="GTFS 压缩包|*.zip"}; if(dlg.ShowDialog()!=true)return false;
            if(new FileInfo(dlg.FileName).Length>ZipLimit)throw new InvalidDataException("ZIP 大于 256 MiB");
            content=File.OpenRead(dlg.FileName); origin=Path.GetFileName(dlg.FileName);
        } else {
            var asset=await SelectRelease(); if(asset==null) return false;
            if(asset.Size>ZipLimit) throw new InvalidDataException("ZIP 大于 256 MiB");
            if(!Confirm($"下载 {asset.Tag} / {asset.Name}？\n预计下载 {asset.Size/1048576d:N2} MiB。")) return false;
            var bytes=await Get(asset.Url);
            if(bytes.LongLength!=asset.Size) throw new InvalidDataException("下载大小不一致，请重新选择版本。");
            content=new MemoryStream(bytes,false); origin="GitHub "+asset.Tag;
        }
        using(content) {
            using var archive=new ZipArchive(content,ZipArchiveMode.Read);
            var calendar=await Task.Run(()=>Calendar(archive)); var dates=calendar.Keys.Order().ToArray();
            var pick=Choose("选择运行日期",origin+"\n按列车始发日期生成独立快照。没有逐站换号证据时，保留完整斜杠车次。",dates,"开始转换");
            if(pick<0)return false;
            string date=dates[pick];
            if(AlreadyDownloaded(date,origin) && !Confirm($"已存在同版本、同日的运行图：{origin} · {date}。\n仍要创建独立副本吗？原有数据包不会被覆盖。"))return false;
            var count=await Task.Run(()=>ConvertFeed(db,archive,calendar[date],date,origin));
            return Confirm($"转换并校验完成：{date}，共 {count:N0} 趟。\n是否添加为独立数据包？不会覆盖或切换当前存档。");
        }
    }
}
