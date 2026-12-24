global using RailwayShared;
using Microsoft.Data.Sqlite;
using System.IO;
using System.Security.Cryptography;

namespace RailwayEditor;

internal sealed class Workshop : IDisposable
{
    public SqliteConnection Db { get; }
    public string FileName { get; }
    public string Id => Path.GetFileNameWithoutExtension(FileName);
    public string Title => Store.Value(Db,"select title from meta");
    public string? Target { get; private set; }
    string? fingerprint;
    readonly FileStream lease;
    static string Fingerprint(string path) { using var f=File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(f)); }
    public void Dispose() { Db.Dispose(); lease.Dispose(); }

    Workshop(string path,string? target)
    {
        FileName=path;
        lease=new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
        try {
            Db=Store.Open(path,true);
            try {
                Store.CheckFile(Db);
                if(target!=null) { Target=target; fingerprint=Fingerprint(target); }
            } catch {Db.Dispose(); throw;}
        } catch { lease.Dispose(); throw; }
    }
    public static Workshop Resume(string path) => new(path,null);
    public static Workshop Create(string? source=null,bool geographyOnly=false,bool editCustom=false,string? title=null)
    {
        string path=Path.Combine(Store.Folder("workspace"),Guid.NewGuid().ToString("N")+".db");
        using(var db=Store.Open(":memory:",true,true)) {
            if(source==null) {
                Store.Run(db,"""
                    PRAGMA user_version=1;
                    CREATE TABLE meta(title TEXT);
                    INSERT INTO meta VALUES('未命名运行图');
                    CREATE TABLE station(code TEXT PRIMARY KEY,name TEXT,py TEXT,short TEXT,city TEXT,province TEXT);
                    CREATE TABLE admin_city(province TEXT,city TEXT,PRIMARY KEY(province,city));
                    CREATE TABLE trip(id TEXT PRIMARY KEY,numbers TEXT,kind TEXT);
                    CREATE TABLE stop(id TEXT REFERENCES trip,seq INTEGER,code TEXT REFERENCES station,arr INTEGER,dep INTEGER,number TEXT,PRIMARY KEY(id,seq));
                    CREATE INDEX calls ON stop(code);
                    """);
            } else {
                using var from=Store.Open(source); Store.CheckFile(from); from.BackupDatabase(db);
            }
            foreach(var col in new[]{"author","version","description","date"})
                if(Store.Value(db,$"select count(*) from pragma_table_info('meta') where name='{col}'")=="0")
                    Store.Run(db,$"alter table meta add column {col} TEXT DEFAULT ''");
            if(Store.Value(db,"select count(*) from sqlite_master where name='admin_province'")=="0") {
                Store.Run(db,"""
                    CREATE TABLE admin_province(province TEXT PRIMARY KEY);
                    UPDATE station SET province='老挝（境外）' WHERE province='境外' AND city='老挝';
                    INSERT OR IGNORE INTO admin_city SELECT province,city FROM station WHERE province='老挝（境外）' AND city='老挝';
                    INSERT INTO admin_province SELECT DISTINCT province FROM admin_city;
                    """);
            }
            if(geographyOnly) Store.Run(db,"DELETE FROM stop; DELETE FROM trip; UPDATE meta SET author='',version='',description='',date=''; VACUUM;");
            if(title!=null) { using var cmd=db.CreateCommand();cmd.CommandText="update meta set title=$title";cmd.Parameters.AddWithValue("$title",title);cmd.ExecuteNonQuery(); }
            Store.Snapshot(db,path);
        }
        return new Workshop(path,editCustom?source:null);
    }
    public string Backup(bool manual=false)
    {
        string dir=Store.Folder(manual?"backups/manual":"backups/auto");
        var path=Path.Combine(dir,$"{Id}_{DateTime.Now:yyyyMMdd_HHmmss_fffffff}.db");
        Store.Snapshot(Db,path);
        if(!manual) foreach(var old in Directory.GetFiles(dir,Id+"_*.db").OrderDescending().Skip(12)) File.Delete(old);
        return path;
    }
    public void BeforeChange()=>Backup();
    public string Publish(bool replace=false,string category="custom")
    {
        string path;
        if(replace) {
            path=Target??throw new InvalidOperationException("当前没有关联的创作包。");
            using var publishLock=new FileStream(path+".publish.lock",FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose);
            if(Fingerprint(path)!=fingerprint) throw new IOException("原包已发生变化，请改为发布新包。");
            using(var old=Store.Open(path)) Store.Snapshot(old,Path.Combine(Store.Folder("backups/auto"),$"original_{Guid.NewGuid():N}.db"));
            Store.Snapshot(Db,path,true,true);
        } else path=Store.Install(FileName,category);
        if(category=="custom") {Target=path;fingerprint=Fingerprint(path);}
        return path;
    }
    public static string Warnings(SqliteConnection db)
    {
        var checks=new (string Label,string Sql)[]{
            ("零车站城市","select 1 from admin_city a where not exists (select 1 from station s where s.city=a.city and s.province=a.province)"),
            ("零城市省级单位","select province from admin_province except select province from admin_city"),
            ("同名站组","select name from station group by name having count(*)>1"),
            ("同号车次组","select numbers from trip group by numbers having count(*)>1"),
            ("重复经过同一站的车次","select distinct id from stop group by id,code having count(*)>1"),
            ("停留超过两小时","select 1 from stop where dep-arr>120"),
            ("跨日车次","select id from stop group by id having max(arr)/1440>min(dep)/1440"),
            ("非常规字头","select 1 from trip where upper(substr(numbers,1,1)) not glob '[GCDZTKYS0-9]'")
        };
        List<string> found=[];
        foreach(var c in checks) {string n=Store.Value(db,$"select count(*) from ({c.Sql})"); if(n!="0") found.Add($"{c.Label}：{n}");}
        return found.Count==0?"没有发现警告。":"以下情况不影响发布：\n"+string.Join("\n",found);
    }
}
