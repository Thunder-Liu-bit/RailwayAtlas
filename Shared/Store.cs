using Microsoft.Data.Sqlite;
using System.IO;

namespace RailwayShared;

public static class Store
{
    public static string Root { get; internal set; } = AppContext.BaseDirectory;
    public static string Folder(string name) => Directory.CreateDirectory(Path.Combine(Root,name)).FullName;
    public static SqliteConnection Open(string path, bool write=false, bool create=false)
    {
        var db=new SqliteConnection(new SqliteConnectionStringBuilder { DataSource=path, Pooling=false, ForeignKeys=true,
            Mode=create?SqliteOpenMode.ReadWriteCreate:write?SqliteOpenMode.ReadWrite:SqliteOpenMode.ReadOnly }.ToString());
        try { db.Open(); Run(db,"PRAGMA trusted_schema=OFF"); return db; }
        catch { db.Dispose(); throw; }
    }
    public static void Run(SqliteConnection db,string sql)
    {
        using var cmd=db.CreateCommand(); cmd.CommandText=sql; cmd.ExecuteNonQuery();
    }
    public static string Value(SqliteConnection db,string sql)
    {
        using var cmd=db.CreateCommand(); cmd.CommandText=sql; return cmd.ExecuteScalar()?.ToString()??"";
    }
    public static void CheckFile(SqliteConnection db)
    {
        if(Value(db,"PRAGMA user_version")!="1" || Value(db,"PRAGMA quick_check")!="ok" || Value(db,"PRAGMA foreign_key_check")!="")
            throw new InvalidDataException("不支持的版本、数据库损坏或存在失效引用。");
        if(Value(db,"select count(*) from sqlite_master where type in ('trigger','view') or upper(sql) like 'CREATE VIRTUAL TABLE%'")!="0")
            throw new InvalidDataException("不支持含触发器、视图或虚拟表的数据包。");
    }
    public static List<string> Validate(SqliteConnection db)
    {
        List<string> issues=[];
        try {
            CheckFile(db);
            using var cmd=db.CreateCommand();
            void Check(string sql,string message) {
                cmd.CommandText=sql+" LIMIT 5";
                using var rows=cmd.ExecuteReader(); while(rows.Read()) issues.Add(message+"："+rows[0]);
            }
            if(Value(db,"select count(*) from meta")!="1" || string.IsNullOrWhiteSpace(Value(db,"select title from meta"))) issues.Add("请填写唯一的数据包标题");
            Check("select province from admin_city where coalesce(trim(province),'')='' or coalesce(trim(city),'')=''","行政区名称为空");
            bool modern=Value(db,"select count(*) from sqlite_master where type='table' and name='admin_province'")=="1";
            if(modern) {
                Check("select province from admin_province where coalesce(trim(province),'')=''","省级单位为空");
                Check("select province from admin_city except select province from admin_province","缺少省级单位");
            }
            Check("select code from station group by upper(code) having count(*)>1","重复电报码");
            Check("select code from station where coalesce(trim(code),'')='' or coalesce(trim(name),'')='' or py is null or short is null","车站信息不完整");
            Check("select code||' '||name from station s where not exists(select 1 from admin_city a where a.province=s.province and a.city=s.city)"+(modern?"":" and not (coalesce(province,'')='境外' and coalesce(city,'')='老挝')"),"未找到车站所属行政区");
            Check("select id from trip group by id having count(*)>1 or coalesce(trim(id),'')='' or coalesce(trim(numbers),'')='' or kind is null","运行编号重复或信息不完整");
            Check("select id from stop except select id from trip","停站引用不存在的车次");
            Check("select code from stop except select code from station","停站引用不存在的车站");
            Check("select numbers from trip left join stop using(id) group by trip.id having count(stop.id)<2","不足两站");
            cmd.CommandText="select t.id,t.numbers,s.seq,s.arr,s.dep,s.number from trip t join stop s on t.id=s.id order by t.id,s.seq";
            using var r=cmd.ExecuteReader();
            string? last=null; string numbers=""; int next=0; long? prev=null; List<string> segments=[];
            void Finish(){
                if(last!=null && (prev!=null || string.Join('/',segments)!=numbers)) issues.Add($"{numbers}（{last}）：终点发车时间应留空，且车次串须与分段车次一致");
            }
            while(issues.Count<40 && r.Read()) {
                var id=r.GetString(0);
                if(id!=last){ Finish(); last=id; numbers=r.GetString(1); next=0; prev=null; segments.Clear(); }
                long? Time(int i)=>r.IsDBNull(i)?null:r.GetValue(i) is long m && m>=0 && m<=int.MaxValue?m:throw new InvalidDataException($"{numbers} 时间须为非负整数分钟");
                var arr=Time(3); var dep=Time(4); var number=r.GetString(5);
                if(r[2] is not long seq || seq!=next || string.IsNullOrWhiteSpace(number) || (next==0 ? arr!=null : prev==null || arr==null || arr<prev) || dep<arr)
                    issues.Add($"{numbers} 第 {next+1} 站：检查站序、分段车次、缺失或逆序的时刻");
                if(number.Contains('/')) {
                    foreach(var part in number.Split('/')) {
                        if(string.IsNullOrWhiteSpace(part)) issues.Add($"{numbers} 第 {next+1} 站：车次串有空号");
                        if(!segments.Contains(part)) segments.Add(part);
                    }
                } else if(!segments.Contains(number)) segments.Add(number);
                prev=dep; next++;
            }
            Finish();
        } catch(Exception ex){ issues.Add(ex.Message); }
        return issues;
    }
    public static void RequireValid(SqliteConnection db)
    {
        var issues=Validate(db); if(issues.Count>0) throw new InvalidDataException(string.Join("\n",issues));
    }
    // SQLite 在线快照包含已提交的 WAL 页。临时文件和目标在同一目录，校验成功才对外可见。
    public static void Snapshot(SqliteConnection db,string path,bool validate=false,bool replace=false)
    {
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var dest=Open(tmp,true,true)) {
                db.BackupDatabase(dest); Run(dest,"pragma journal_mode=delete");
                if(validate) RequireValid(dest); else CheckFile(dest);
            }
            if(replace) File.Replace(tmp,path,null); else File.Move(tmp,path);
        } finally { File.Delete(tmp); }
    }
    public static string Install(string source,string category)
    {
        if(category is not ("custom" or "imported" or "downloaded")) throw new ArgumentException("未知数据包目录");
        using var db=Open(source);
        var path=Path.Combine(Folder("data/"+category),Guid.NewGuid().ToString("N")+".db");
        Snapshot(db,path,true); return path;
    }
}
