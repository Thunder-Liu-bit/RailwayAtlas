using Microsoft.Data.Sqlite;
using System.IO;
using System.IO.Compression;

namespace RailwayEditor;
internal static partial class Exchange
{
    internal static void LoadExample(SqliteConnection db)=>ApplyCsv(db,Path.Combine(AppContext.BaseDirectory,"CSV示例"),0);
    internal static void SelfTest(SqliteConnection db,Action<string> report)
    {
        using(var demo=Copy(db)) {
            LoadExample(demo);
            Store.RequireValid(demo);
            if(Store.Value(demo,"select numbers from trip")!="V8/N7" || Store.Value(demo,"select count(*) from stop")!="4")
                throw new InvalidDataException("发布目录内的示例运行图导入失败");
        }
        using var tmp=Copy(db);
        Run(tmp,"delete from stop;delete from trip;delete from station;delete from admin_city;delete from admin_province;delete from meta;"+
            "insert into meta(title,author,version,description,date) values('test','','','','');"+
            "insert into admin_province(province) values('虚构省'),('空省');insert into admin_city(province,city) values('虚构省','乙市');"+
            "insert into station(code,name,py,short,city,province) values ('AAA','甲','','','乙市','虚构省'),('BBB','乙','','','乙市','虚构省');");
        using var stream=new MemoryStream();
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)) {
            void Entry(string name,string body) {using var w=new StreamWriter(zip.CreateEntry(name+".txt").Open(),Utf8);w.Write(body);}
            Entry("calendar_dates","service_id,date,exception_type\nS,20261224,1\n");
            Entry("trips","trip_id,service_id,route_id,trip_short_name\n01,S,T,Z1\n02,S,V,V8\n");
            Entry("routes","route_id,route_short_name\nT,Z1/Z2\nV,V8/V9\n");
            Entry("stops","stop_id,stop_name\nAAA,甲\nBBB,乙\n");
            Entry("train_numbers","trip_id,start_sequence,train_number\n01,2,Z2\n");
            Entry("stop_times","trip_id,stop_sequence,stop_id,arrival_time,departure_time\n01,2,BBB,00:05:00,\n01,1,AAA,,23:59:00\n02,1,BBB,,20:00:00\n02,2,AAA,24:15:00,\n");
        }
        stream.Position=0;
        using(var archive=new ZipArchive(stream,ZipArchiveMode.Read)) {
            if(ConvertFeed(tmp,archive,Calendar(archive)["20261224"],"20261224","fixture")!=2 ||
                Store.Value(tmp,"select arr from stop where number='Z2'")!="1445" || Store.Value(tmp,"select count(*) from stop where number='V8/V9'")!="2")
                throw new InvalidDataException("GTFS 跨日或换号处理失败");
        }
        Run(tmp,"update meta set author='=1+1',description='说明,\"换行\"\r\n第二行'");
        var folder=Directory.CreateTempSubdirectory("rail-csv-");
        try {
            WriteCsv(tmp,folder.FullName,false);
            using var imported=Copy(tmp); ApplyCsv(imported,folder.FullName,0); Store.RequireValid(imported);
            foreach(var table in Tables) {
                var a=Query(tmp,table.Sql).Select(r=>string.Join('\t',r)); var b=Query(imported,table.Sql).Select(r=>string.Join('\t',r));
                if(!a.SequenceEqual(b))throw new InvalidDataException(table.File+" 往返结果不一致");
            }
        } finally { foreach(var t in Tables) File.Delete(Path.Combine(folder.FullName,t.File)); folder.Delete(); }
        const string local="scratch/compare/gtfs-20261223.zip";
        if(File.Exists(local) && Store.Value(db,"select count(*) from station where code='BJP'")=="1") {
            using var test=Copy(db); Run(test,"delete from stop;delete from trip;");
            using var archive=ZipFile.OpenRead(local); var dates=Calendar(archive);
            var count=ConvertFeed(test,archive,dates["20261224"],"20261224",local);
            if(count<5000) throw new InvalidDataException("GTFS 本地快照异常");
            report($"真实 GTFS 20261224：{count} 趟，{Store.Value(test,"select count(*) from stop")} 条停站");
            var full=Directory.CreateTempSubdirectory("rail-full-csv-");
            try {
                WriteCsv(test,full.FullName,false);
                using var back=Copy(db);ApplyCsv(back,full.FullName,0);Store.RequireValid(back);
                foreach(var table in Tables){
                    var original=Query(test,table.Sql).Select(r=>string.Join('\t',r));
                    if(!original.SequenceEqual(Query(back,table.Sql).Select(r=>string.Join('\t',r))))
                        throw new InvalidDataException(table.File+" 全量往返不一致");
                }
                report("真实快照五表 CSV 逐行回读一致");
            }finally{full.Delete(true);}
        }
    }
}
