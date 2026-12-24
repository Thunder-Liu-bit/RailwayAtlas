using System.IO;
using RailwayShared;

namespace RailwayDesk;

public partial class MainWindow
{
    void TestPackages(){
        static void Check(bool result,string message){if(!result)throw new Exception(message);}
        var root=Directory.CreateTempSubdirectory("RailwayDesk-tests-");
        try{
            var library=new Library(root.FullName);
            var builtin=Path.Combine(Directory.CreateDirectory(Path.Combine(library.Data,"builtin")).FullName,"empty.db");
            var custom=Path.Combine(Directory.CreateDirectory(Path.Combine(library.Data,"custom","nested")).FullName,"world.db");
            using(var db=Store.Open(builtin,true,true)){
                Store.Run(db,"""
                    pragma user_version=1;
                    create table meta(title text,author text,version text,description text,date text);
                    insert into meta values('样例','作者','v2','测试独立包','2035-01-01');
                    create table admin_province(province text primary key);
                    create table admin_city(province text,city text,primary key(province,city));
                    create table station(code text primary key,name text,py text,short text,city text,province text);
                    create table trip(id text primary key,numbers text,kind text);
                    create table stop(id text references trip,seq integer,code text references station,arr integer,dep integer,number text,primary key(id,seq));
                    """);
                Store.Snapshot(db,custom,true);
            }
            using(var db=Store.Open(custom,true)){
                Store.Run(db,"""
                    insert into admin_province values('空省'),('山国');
                    insert into admin_city values('山国','东'),('山国','西'),('山国','空市');
                    insert into station values('aa','山口','','','东','山国'),('bb','山口','','','西','山国');
                    insert into trip values('01','xQ123456789012','xQ');
                    insert into stop values('01',0,'aa',null,1439,'xQ123456789012'),('01',1,'bb',1441,null,'xQ123456789012');
                    """);
            }
            Check(library.Files().Count()==2,"scan recursive library");
            var info=Library.Describe(custom,"玩家创作",custom);
            Check(info.Author=="作者"&&info.State=="使用中"&&info.Trains==1&&info.Stations==2&&info.Version=="v2","metadata");
            library.Remember(custom);LoadStartup(library);
            Check(packPath==custom&&trips.Count==1&&RankGrid.Items.Count==1,"remembered custom world");
            var manager=new PackManager(library,packPath,false,_=>false);
            Check(manager.Packs.Items.Count==2&&manager.Use.IsEnabled&&manager.Details.Text.Contains("测试独立包"),"manager selection");
            manager.Close();
            ProvinceList.SelectedItem="空省";Check(ProvinceList.SelectedItem!=null&&CityList.Items.Count==0,"empty province");
            ProvinceList.SelectedItem="山国";CityList.SelectedItem="空市";
            Check(CityList.SelectedItem!=null&&CityStationList.Items.Count==0,"empty city");
            Check(Resolve("山口")==null&&Resolve("AA")?.City=="东"&&Resolve("bb")?.City=="西","duplicate station names");
            ShowStation(stations["aa"]);Check(StationSearch.Text=="aa"&&StationGrid.Items.Count==1,"duplicate station query");
            TrainSearch.Text="XQ123456789012";TrainSearch_Click(this,new());Check(TrainGrid.Items.Count==2,"custom train");
            FromSearch.Text="aa";ToSearch.Text="bb";BetweenSearch_Click(this,new());
            Check(BetweenGrid.Items.Cast<Row>().Single().ToTime=="00:01 次日","same names across cities");
            Check(LoadPack(builtin)&&currentStation==null&&RankGrid.Items.Count==0&&stations.Count==0&&regions.Count==0,"empty world");
            Check(library.Remembered()==custom,"temporary load changed settings");
            File.WriteAllText(custom,"not a database");LoadStartup(library);
            Check(packPath==builtin&&StatusText.Text.Contains("临时加载"),"corrupt fallback");
            library.Remember(Path.Combine(library.Data,"missing.db"));LoadStartup(library);
            Check(packPath==builtin&&StatusText.Text.Contains("移走"),"missing fallback");
        }finally{root.Delete(true);}
    }
}
