using System.IO;
using System.Windows;

namespace RailwayEditor;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if(e.Args is ["--export-example"] or ["--build-snapshot",_,_,_,_]) {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try {
                var temporary=Directory.CreateTempSubdirectory("RailwayAtlas-example-");
                try {
                    Store.Root=temporary.FullName;
                    using var sample=Workshop.Create();
                    bool real=e.Args.Length==5;
                    if(real)Exchange.BuildSnapshot(sample.Db,e.Args[1],e.Args[2],e.Args[3],e.Args[4]);
                    else Exchange.LoadExample(sample.Db);
                    Store.RequireValid(sample.Db);
                    var data=Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory,"data"));
                    Store.Snapshot(sample.Db,Path.Combine(data.FullName,real?$"RailwayData-{e.Args[2]}.db":"bay-night.db"),true);
                } finally { temporary.Delete(true); }
                Shutdown(0);
            } catch(Exception ex) { Console.Error.WriteLine(ex); Shutdown(1); }
            return;
        }
        if(e.Args is ["--test",var log]) {
            ShutdownMode=ShutdownMode.OnExplicitShutdown;
            try {
                var temporary=Directory.CreateTempSubdirectory("RailwayEditor-test-");
                try {
                    Store.Root=temporary.FullName;
                    foreach(var name in new[]{"20261224.db","20261228.db"}) {
                        string original=Path.Combine(AppContext.BaseDirectory,"data",name);
                        if(File.Exists(original))File.Copy(original,Path.Combine(Store.Folder("data"),name));
                    }
                    RunTests(log);
                } finally { temporary.Delete(true); }
                Shutdown(0);
            }
            catch(Exception ex){ File.AppendAllText(log,ex.ToString()); Shutdown(1); }
            return;
        }
        new MainWindow().Show();
    }
    static void RunTests(string log)
    {
        File.WriteAllText(log,"");
        void Pass(string label)=>File.AppendAllText(log,label+Environment.NewLine);
        void Assert(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
        var ui=new MainWindow();ui.Measure(new Size(1200,800));ui.Arrange(new Rect(0,0,1200,800));
        Pass("工坊窗口和数据包列表初始化");
        List<string> files=[];
        try {
            var packs=Path.Combine(AppContext.BaseDirectory,"data");
            if(Directory.Exists(packs))foreach(var file in Directory.EnumerateFiles(packs,"RailwayData-????????.db")) {
                using var pack=Store.Open(file);
                Store.RequireValid(pack);
                var date=Store.Value(pack,"select date from meta");
                Assert(Path.GetFileName(file)==$"RailwayData-{date}.db","运行图日期不符");
                using var draft=Workshop.Create(file);
                Store.RequireValid(draft.Db);
                var trips=Store.Value(pack,"select count(*) from trip");
                Assert(trips!="0" && Store.Value(draft.Db,"select count(*) from trip")==trips,"运行图副本车次数不符");
                Pass($"{date} 内置包只读校验及创建工作副本：{trips} 趟");
            }
            foreach(var (name,count) in new[]{("20261224","10926"),("20261228","11705")}) {
                var path=Path.Combine(Store.Root,"data",name+".db");
                if(!File.Exists(path)){Pass("未附本地快照，跳过："+name);continue;}
                using var source=Store.Open(path);Store.RequireValid(source);
                using var copy=Workshop.Create(path);files.Add(copy.FileName);Store.RequireValid(copy.Db);
                Assert(Store.Value(copy.Db,"select count(*) from trip")==count,name);
                Assert(Store.Value(copy.Db,"select count(*) from station where province='境外'")=="0","老挝未迁移");
                Pass(name+" 只读旧包 / 副本迁移 / 逐站校验："+count);
            }
            string restored;
            using(var empty=Workshop.Create()) {
                restored=empty.FileName;
                files.Add(empty.FileName);Store.RequireValid(empty.Db);
                Store.Run(empty.Db,"insert into admin_province values('空省'); insert into trip values('id','V1','V');");
                Assert(Store.Validate(empty.Db).Count>0,"空车次未拦截");
                Store.Run(empty.Db,"""
                    insert into admin_city values('空省','城市');
                    insert into station values('A','站','','','城市','空省'),('B','站','','','城市','空省');
                    insert into stop values('id',0,'A',NULL,1430,'V1'),('id',1,'B',30,NULL,'V1');
                    """);
                Assert(Store.Validate(empty.Db).Count>0,"时间逆序未拦截");Store.Run(empty.Db,"update stop set arr=1470 where seq=1");
                Store.RequireValid(empty.Db);Assert(Workshop.Warnings(empty.Db).Contains("跨日"),"跨日警告");
                files.Add(empty.Backup());files.Add(empty.Backup(true));
                var target=empty.Publish();files.Add(target);
                Store.Run(empty.Db,"update meta set title='更新测试'");
                var before=Directory.GetFiles(Store.Folder("backups/auto"),"original_*.db");
                empty.Publish(true);
                var original=Directory.GetFiles(Store.Folder("backups/auto"),"original_*.db").Except(before).Single();files.Add(original);
                using var old=Store.Open(original);using var after=Store.Open(target);
                Assert(Store.Value(old,"select title from meta")=="未命名运行图" && Store.Value(after,"select title from meta")=="更新测试","备份或覆盖错误");
                Pass("新建 / 草稿拦截 / 同名站 / 跨日 / 备份 / 发布及原子更新");
            }
            ui.TestNavigation(restored);Pass("重开草稿及全部导航页布局");
            var basis=Path.Combine(Store.Root,"data","20261228.db");bool hasLocal=File.Exists(basis);
            if(!hasLocal){using var sample=Workshop.Create();Exchange.LoadExample(sample.Db);basis=sample.FileName;files.Add(basis);Pass("使用海湾夜行线测试基础资料继承");}
            using var basic=Workshop.Create(basis,true);files.Add(basic.FileName);
            Store.RequireValid(basic.Db);Assert(Store.Value(basic.Db,"select count(*) from trip")=="0","未清空车次");
            Assert(Store.Value(basic.Db,"select count(*) from station")== (hasLocal?"3897":"4"),"继承车站数量错误");
            var guarded=false;
            try { using var duplicate=Workshop.Resume(basic.FileName); }catch(IOException){guarded=true;}
            Assert(guarded,"不能重复编辑同一草稿");
            var duplicatePath=Store.Install(basic.FileName,"downloaded");files.Add(duplicatePath);
            var secondPath=Store.Install(basic.FileName,"downloaded");files.Add(secondPath);
            Assert(duplicatePath!=secondPath && File.Exists(duplicatePath),"同版下载覆盖旧包");
            Pass("继承基础资料 / 草稿互斥 / 同版独立安装");
            Trips.SelfTest(basic.Db);Pass("车次编辑 / 途中换号 / 反向 / 跨日");
            Geography.SelfTest(basic.Db);Pass("行政区划 / 车站");
            Exchange.SelfTest(basic.Db,Pass);Pass("示例导入 / CSV 往返 / GTFS");
            Pass("OK");
        } finally {foreach(var file in files)File.Delete(file);ui.Close();}
    }
}
