using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Diagnostics;
using Microsoft.Data.Sqlite;
using RailwayShared;

namespace RailwayDesk;
public partial class MainWindow : Window
{
    record Station(string Code,string Name,string Py,string Short,string City,string Province)
    {
        public string Display => Province=="待核实"||City=="待核实"?$"{Name}    {Code}    （归属待核实·点百度搜索）":$"{Name}    {Code}    {Py}";
        public override string ToString() => Display;
    }
    record Stop(Station Station,int? Arr,int? Dep,string Number);
    record Trip(string Number,string Kind,List<Stop> Stops);
    record Call(Trip Trip,int Index);
    record RankRow(Trip Trip){
        public string Number=>Trip.Number; public string Kind=>Trip.Kind;
        public string Origin=>Trip.Stops[0].Station.Name; public string Destination=>Trip.Stops[^1].Station.Name;
        public string OriginTime=>F(Trip.Stops[0].Dep); public string DestinationTime=>F(Trip.Stops[^1].Arr);
        public string Duration=>Dur(Trip.Stops[0].Dep,Trip.Stops[^1].Arr);
        public string TrainSort=>TrainKey(Number); public int DepartureMinutes=>Trip.Stops[0].Dep??int.MaxValue; public int ArrivalMinutes=>Trip.Stops[^1].Arr??int.MaxValue;
        public int DurationMinutes=>(Trip.Stops[^1].Arr is int b&&Trip.Stops[0].Dep is int a)?b-a:int.MaxValue;
        public int StopCount=>Trip.Stops.Count; public string Areas=>string.Join("、",Trip.Stops.Select(s=>$"{s.Station.Province}/{s.Station.City}").Distinct());
    }
    Dictionary<string,Station> stations=new();
    Dictionary<string,List<Call>> calls=new();
    List<Trip> trips=[];
    Station? currentStation;
    static readonly Library Packages=new(AppContext.BaseDirectory);
    static string Folder=>Packages.Data;
    string packPath="";
    bool preview;
    Dictionary<string,SortedSet<string>> regions=new();
    HashSet<string> duplicateNames=new();
    public MainWindow()
    {
        InitializeComponent();
        SetupTables();
        FromSearch.TextChanged+=ClearRange;
        ToSearch.TextChanged+=ClearRange;
        FromSearch.KeyDown+=(_,e)=>{if(e.Key==Key.Enter) BetweenSearch_Click(this,e);};
        ToSearch.KeyDown+=(_,e)=>{if(e.Key==Key.Enter) BetweenSearch_Click(this,e);};
        var args=Environment.GetCommandLineArgs();
        if(args is [_,"--test",var log]){
            try {
                if(File.Exists(Path.Combine(Folder,"20261224.db")) && File.Exists(Path.Combine(Folder,"20261228.db"))){
                    LoadPack(Path.Combine(Folder,"20261224.db")); Test(); File.WriteAllText(log,"OK");
                }else{
                    if(Directory.Exists(Folder))foreach(var snapshot in Directory.GetFiles(Folder,"RailwayData-*.db")){
                        if(!LoadPack(snapshot) || trips.Count==0 || stations.Count<3320 || stations["BJP"].Name!="北京" || stations["ECW"].City!="凉山彝族自治州" || stations["SCT"].City!="丹东市")throw new InvalidDataException("内置 GTFS 启动验证失败");
                        ShowStation(stations["BJP"]);
                        if(StationGrid.Items.Count==0)throw new InvalidDataException("北京站查询无结果");
                    }
                    TestPackages();File.WriteAllText(log,"OK");
                }
            }catch(Exception ex){File.WriteAllText(log,ex.ToString());Environment.ExitCode=1;}
            Application.Current.Shutdown();
        }else if(args is [_,"--preview",var file]){
            preview=true;Title+=" · 临时预览（不改变默认数据包）";
            if(!LoadPack(file))Edition.Text="预览失败，请检查数据包";
        }else LoadStartup(Packages);
    }
    void LoadStartup(Library library){
        string? last=null;string problem="";
        try{last=library.Remembered();}catch{problem="上次设置无法读取";}
        var files=library.Files().Select(p=>p.FileName).OrderByDescending(path=>Path.GetDirectoryName(path)==library.Data && Path.GetFileName(path).StartsWith("RailwayData-",StringComparison.OrdinalIgnoreCase)).ToList();
        var chosen=files.Find(p=>p.Equals(last,StringComparison.OrdinalIgnoreCase));
        if(chosen!=null && LoadPack(chosen))return;
        if(last!=null)problem=chosen==null?"上次启用的数据包已移走或删除":"上次启用的数据包无法读取";
        foreach(var file in files){
            if(file==chosen)continue;
            if(LoadPack(file)){
                if(problem.Length>0)StatusText.Text=problem+"，已临时加载 "+Path.GetFileName(file)+"。可在「数据包管理」中重新选择。";
                return;
            }
            problem="发现无法读取的数据包";
        }
        Edition.Text="无可用数据包";
        StatusText.Text="未能加载有效数据包，请在「数据包管理」中导入或重新选择。";
    }
    void SetupTables(){
        StationGrid.CanUserSortColumns=true;
        TrainGrid.CanUserSortColumns=true;
        BetweenGrid.CanUserSortColumns=true;
        RankGrid.CanUserSortColumns=true;
    }
    void Test(){
        void Check(bool pass,string name){if(!pass) throw new Exception(name);}
        Check(trips.Count==10926,"trips: "+StatusText.Text);
        Check(stations.Values.All(x=>x.Province is not ("待核实" or "#N/A" or "老挝") && x.City!="待核实"),"unresolved geography");
        Check(stations["ETW"].Province=="重庆" && stations["ETW"].City=="重庆","秀山归属");
        Check(stations["ECW"].Province=="四川" && stations["ECW"].City=="凉山彝族自治州","西昌归属");
        Check(stations["MEW"].City=="遵义市" && stations["XUW"].Province=="云南" && stations["YGR"].City=="吐鲁番市" && stations["LIJ"].City=="定西市","边界站归属");
        Check(stations["UXK"].City=="济南市" && stations["BNA"].City=="广州市","新旧目录归属");
         Check(ProvinceList.Items.Cast<string>().Contains("老挝（境外）"),"foreign province list");
        ProvinceList.SelectedItem="四川";
        Check(CityList.Items.Cast<string>().Contains("凉山彝族自治州") && CityList.Items.Cast<string>().Contains("甘孜藏族自治州") && !CityList.Items.Cast<string>().Contains("西昌"),"city hierarchy");
        CityList.SelectedItem="甘孜藏族自治州";
        Check(CityStationList.Items.Count==0 && StatusText.Text.Contains("没有收录该行政区"),"zero-station prefecture");
        ProvinceList.SelectedItem="辽宁"; CityList.SelectedItem="丹东市"; Tabs.SelectedIndex=4;
        CityStationList.SelectedItem=stations["SCT"];
        Check(Tabs.SelectedIndex==0 && StationSearch.Text=="石城" && StationGrid.Items.Count>0,"region");
        Check(stations["SDG"].Province=="江西","SDG");
        TrainSearch.Text="g1"; TrainSearch_Click(this,new()); Check(TrainGrid.Items.Count==7,"G1");
        FromSearch.Text="北京南"; ToSearch.Text="上海虹桥"; BetweenSearch_Click(this,new());
        Check(BetweenGrid.Items.Cast<Row>().Any(x=>x.Number=="G1" && x.Duration=="4小时54分"),"between");
        Check(F(1445)=="00:05 次日","night");
        LoadPack(Path.Combine(Folder,"20261228.db"));Check(trips.Count==11705,"new");
        LoadPack("missing.db");Check(trips.Count==11705,"fallback");
        TestPackages();
    }
    void Choose(object s,RoutedEventArgs e){
        var manager=new PackManager(Packages,packPath,preview,file=>{
            if(!LoadPack(file)){
                MessageBox.Show(StatusText.Text,"数据包未启用",MessageBoxButton.OK,MessageBoxImage.Warning);return false;
            }
            if(!preview)try{Packages.Remember(packPath);}catch(Exception ex){StatusText.Text="已启用，但无法记住选择："+ex.Message;}
            return true;
        }){Owner=this};
        manager.ShowDialog();
    }
    bool LoadPack(string path){
        try{
            using var db=Library.Open(path);using var cmd=db.CreateCommand();
            var errors=Store.Validate(db);
            if(errors.Count!=0)throw new InvalidDataException(string.Join("；",errors.Take(4)));
            string Scalar(string sql){cmd.CommandText=sql;return cmd.ExecuteScalar()?.ToString()??"";}
            string title=Scalar("select title from meta");
            Dictionary<string,SortedSet<string>> areas=new();
            bool modern=Scalar("select 1 from sqlite_master where type='table' and name='admin_province'")=="1";
            if(modern){
                cmd.CommandText="select province from admin_province";
                using var provinces=cmd.ExecuteReader();while(provinces.Read())areas[provinces.GetString(0)]=[];
            }
            void AddCity(string province,string city){
                if(!areas.TryGetValue(province,out var cities))areas[province]=cities=[];
                cities.Add(city);
            }
            cmd.CommandText="select province,city from admin_city";
            using(var admin=cmd.ExecuteReader())while(admin.Read())AddCity(admin.GetString(0),admin.GetString(1));
            Dictionary<string,Station> map=new();Dictionary<string,Trip> services=new();Dictionary<string,List<Call>> index=new();
            cmd.CommandText="select code,name,py,short,city,province from station";
            using(var r=cmd.ExecuteReader()) while(r.Read()){
                var station=new Station(r.GetString(0),r.GetString(1),r[2].ToString()??"",r[3].ToString()??"",r.GetString(4),r.GetString(5));
                map.Add(station.Code,station);AddCity(station.Province,station.City);
            }
            // Legacy snapshots stored Laos as a country in the city column.
            if(!modern && areas.TryGetValue("境外",out var abroad)&&abroad.SetEquals(["老挝"])){
                areas.Remove("境外");AddCity("老挝（境外）","老挝");
                foreach(var x in map.Values.Where(x=>x.Province=="境外").ToArray())map[x.Code]=x with {Province="老挝（境外）"};
            }
            cmd.CommandText="select id,numbers,kind from trip";
            using(var r=cmd.ExecuteReader()) while(r.Read()) services.Add(r.GetString(0),new(r.GetString(1),r.GetString(2),[]));
            cmd.CommandText="select id,code,arr,dep,number from stop order by id,seq";
            using(var r=cmd.ExecuteReader()) while(r.Read()){
                var t=services[r.GetString(0)];var c=r.GetString(1);
                if(!index.ContainsKey(c)) index[c]=[];
                index[c].Add(new(t,t.Stops.Count));
                t.Stops.Add(new(map[c],r.IsDBNull(2)?null:r.GetInt32(2),r.IsDBNull(3)?null:r.GetInt32(3),r.GetString(4)));
            }
            if(services.Values.Any(t=>t.Stops.Count<2)) throw new InvalidDataException("缺少时刻");
            ClearRange();currentStation=null;regions=areas;
            duplicateNames=map.Values.GroupBy(x=>x.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1).Select(g=>g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            stations=map;trips=services.Values.ToList();calls=index;packPath=Path.GetFullPath(path);
            StationSearch.Clear();TrainSearch.Clear();FromSearch.Clear();ToSearch.Clear();
            StartRole.SelectedIndex=EndRole.SelectedIndex=0;Strict.IsChecked=false;
            StationOriginFilter.IsChecked=StationViaFilter.IsChecked=StationEndFilter.IsChecked=true;
            RefreshRankings();ProvinceList.ItemsSource=regions.Keys.Order().ToArray();
            CityList.ItemsSource=CityStationList.ItemsSource=StationGrid.ItemsSource=TrainGrid.ItemsSource=BetweenGrid.ItemsSource=null;
            TrainSummary.Text="";Edition.Text=$"{title}    ·    {map.Count:N0} 站    /    {trips.Count:N0} 趟";
            StatusText.Text=trips.Count==0?"本包暂无列车，可在省市查车站中浏览行政区划。":"输入站名或电报码查询；同名车站请使用电报码。双击结果行查看详情。";
            return true;
        }catch(Exception ex){StatusText.Text="未切换数据包："+ex.Message;return false;}
    }
    void RefreshRankings(){
        var rows=trips.Select(t=>new RankRow(t)).OrderBy(r=>r.TrainSort).ThenBy(r=>r.DepartureMinutes).ToArray();
        RankGrid.ItemsSource=rows;
        if(rows.Length==0){RankSummary.Text="本包没有车次";return;}
        var earliest=rows.OrderBy(r=>r.DepartureMinutes).First();var latest=rows.OrderByDescending(r=>r.DepartureMinutes).First();var longest=rows.OrderByDescending(r=>r.DurationMinutes).First();
        RankSummary.Text=$"共 {rows.Length:N0} 趟 · 默认按车次排序 · 最早 {earliest.Number} {earliest.Origin} {earliest.OriginTime} · 最晚 {latest.Number} {latest.Origin} {latest.OriginTime} · 时长王 {longest.Number} {longest.Duration} · 双击车次查看完整经过站";
    }
    static string F(int? m){if(m is not int v)return "—";var suffix=(v/1440) switch {0=>"",1=>" 次日",var n=>$" +{n}日"};return $"{v/60%24:00}:{v%60:00}{suffix}";}
    static string Dur(int? a,int? b)=>b-a is int v?$"{v/60}小时{v%60:00}分":"—";
    Station? Resolve(string input){
        var q=input.Trim();
        if(q.Length==0){StatusText.Text="请填写车站";return null;}
        var all=stations.Values;
        bool Same(string text)=>text.Equals(q,StringComparison.OrdinalIgnoreCase);
        if(stations.TryGetValue(q,out var exact))return exact;
        var matches=all.Where(x=>Same(x.Name)).ToArray();
        if(matches.Length==0)matches=all.Where(x=>Same(x.Code)||Same(x.Name+"站")).ToArray();
        if(matches.Length==0)matches=all.Where(x=>Same(x.Py)||Same(x.Short)||x.Name.Contains(q,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(matches.Length==1)return matches[0];
        StatusText.Text=matches.Length==0?"未找到该站，请检查站名":"请用电报码指定："+string.Join("、",matches.Take(8).Select(x=>x.Name+" "+x.Code));return null;
    }
    record Row(Trip Trip,Stop A,Stop B){
         public string Number=>Trip.Number;
         public string ToStation=>B.Station.Name;
         public string FromCode=>A.Station.Code; public string ToCode=>B.Station.Code;
         public string Station=>A.Station.Name;
         public string TrainSort=>TrainKey(Number); public string OriginSort=>Origin; public string DestinationSort=>Destination;
         public int OriginMinutes=>Trip.Stops[0].Dep??int.MaxValue; public int DestinationMinutes=>Trip.Stops[^1].Arr??int.MaxValue;
         public int ArrivalMinutes=>A.Arr??int.MaxValue; public int DepartureMinutes=>A.Dep??int.MaxValue;
         public int FromMinutes=>A.Dep??int.MaxValue; public int ToMinutes=>B.Arr??int.MaxValue; public int DurationMinutes=>(B.Arr is int bb&&A.Dep is int aa)?bb-aa:int.MaxValue;
         public string TotalDuration=>Dur(Trip.Stops[0].Dep,Trip.Stops[^1].Arr);
         public int TotalMinutes=>(Trip.Stops[^1].Arr is int bb&&Trip.Stops[0].Dep is int aa)?bb-aa:int.MaxValue;
         public string Via=>string.Join("、",Trip.Stops.SkipWhile(s=>s!=A).Skip(1).TakeWhile(s=>s!=B).Select(s=>s.Station.Name));
        public string Origin=>Trip.Stops[0].Station.Name; public string Destination=>Trip.Stops[^1].Station.Name;
        public string OriginTime=>F(Trip.Stops[0].Dep);public string DestinationTime=>F(Trip.Stops[^1].Arr);
        public string Arrival=>F(A.Arr);public string Departure=>F(A.Dep);
        public string FromTime=>F(A.Dep);public string ToTime=>F(B.Arr);public string Duration=>Dur(A.Dep,B.Arr);
    }
    void ShowStation(Station x){
        currentStation=x;StationSearch.Text=duplicateNames.Contains(x.Name)?x.Code:x.Name;Tabs.SelectedIndex=0;RefreshStationRows();
    }
    void RefreshStationRows(){
        if(currentStation is null)return;
        var rows=calls.GetValueOrDefault(currentStation.Code,[]).Select(c=>new Row(c.Trip,c.Trip.Stops[c.Index],c.Trip.Stops[c.Index]))
            .Where(r=>RoleChecked(RoleAt(r.Trip,r.A)))
            .OrderBy(r=>(r.A.Dep??r.A.Arr)%1440).ToArray();
        StationGrid.ItemsSource=rows;if(rows.Length>0)StationGrid.ScrollIntoView(rows[0]);
        StatusText.Text=$"{currentStation.Province} · {currentStation.City}    {currentStation.Name}站  {currentStation.Code}    /    当前筛选显示 {rows.Length} 条停站记录";
    }
    bool RoleChecked(string role)=>role switch{"始发"=>StationOriginFilter.IsChecked==true,"终到"=>StationEndFilter.IsChecked==true,_=>StationViaFilter.IsChecked==true};
    static string RoleAt(Trip t,Stop s){var i=t.Stops.IndexOf(s);return i==0?"始发":i==t.Stops.Count-1?"终到":"经过";}
    void FilterChanged(object s,RoutedEventArgs e){RefreshStationRows();}
    void StationSearch_Click(object s,RoutedEventArgs e){currentStation=null;StationGrid.ItemsSource=null;if(Resolve(StationSearch.Text) is Station x)ShowStation(x);}
    void StationSearch_KeyDown(object s,KeyEventArgs e){if(e.Key==Key.Enter)StationSearch_Click(s,e);}
    record TrainRow(int Seq,Stop Stop,int? Start){
         public string Number=>Stop.Number;
         public string Station=>Stop.Station.Name;public string Arrival=>F(Stop.Arr);public string Departure=>F(Stop.Dep);
         public string Dwell=>Stop.Dep-Stop.Arr is int d?$"{d} 分钟":"—";
         public string Elapsed=>Dur(Start,Stop.Arr);
         public int ArrivalMinutes=>Stop.Arr??int.MaxValue; public int DepartureMinutes=>Stop.Dep??int.MaxValue;
         public int DwellMinutes=>Stop.Dep-Stop.Arr??int.MaxValue; public int ElapsedMinutes=>Stop.Arr is int a&&Start is int s?a-s:int.MaxValue;
    }
    void ShowTrain(Trip t){
        Tabs.SelectedIndex=1;TrainSearch.Text=t.Number;
        TrainGrid.ItemsSource=t.Stops.Select((z,i)=>new TrainRow(i+1,z,t.Stops[0].Dep)).ToArray();
        TrainSummary.Text=$"{t.Number}   ·   {t.Stops[0].Station.Name} → {t.Stops[^1].Station.Name}   ·   {t.Stops.Count} 站   ·   {Dur(t.Stops[0].Dep,t.Stops[^1].Arr)}";
        StatusText.Text="途中换号：总车次串按运行顺序以 / 分隔，「当前车次」列显示该站所在区段号；双击站名查看该站全部列车";
    }
    void TrainSearch_Click(object s,RoutedEventArgs e){
        var q=TrainSearch.Text.Trim();var hits=trips.Where(t=>t.Number.Equals(q,StringComparison.OrdinalIgnoreCase)||t.Number.Split('/').Contains(q,StringComparer.OrdinalIgnoreCase)).ToList();
        TrainGrid.ItemsSource=null;TrainSummary.Text="";
        if(hits.Count==0){StatusText.Text="本包未找到该车次";return;}
        ShowTrain(hits[0]);if(hits.Count>1)StatusText.Text=$"本包有 {hits.Count} 项同号记录，显示第一项；可从车站表双击对应行查看其他方案。";
    }
    void TrainSearch_KeyDown(object s,KeyEventArgs e){if(e.Key==Key.Enter)TrainSearch_Click(s,e);}
    void RankGrid_Click(object s,MouseButtonEventArgs e){if(RankGrid.SelectedItem is RankRow r)ShowTrain(r.Trip);}
    void BetweenSearch_Click(object s,RoutedEventArgs e){
        ClearRange();
        if(Resolve(FromSearch.Text) is not Station a||Resolve(ToSearch.Text) is not Station b)return;
        if(a==b){StatusText.Text="请选择不同的车站";return;}
        static bool LegacyLaos(Station x)=>x.Province=="老挝（境外）"&&x.City=="老挝";
        expandable=!LegacyLaos(a)&&!LegacyLaos(b)&&(a.Province,a.City)!=(b.Province,b.City);
        startRange=MakeRange(a,StartPanel,StartOnly);
        endRange=MakeRange(b,EndPanel,EndOnly);
        RangeBox.Visibility=expandable?Visibility.Visible:Visibility.Collapsed;
        Strict.IsEnabled=expandable;
        RefreshRange();
    }
    sealed record Scope(Station Input,CheckBox Only,WrapPanel Panel,Dictionary<Station,CheckBox> Options){
        public HashSet<string> Selected(bool exact){
            Only.IsEnabled=!exact;
            var locked=exact||Only.IsChecked==true;
            Panel.IsEnabled=!locked;
            return locked?[Input.Code]:Options.Where(p=>p.Value.IsChecked==true).Select(p=>p.Key.Code).ToHashSet();
        }
    }
    Scope? startRange,endRange;
    bool expandable;
    void ClearRange(object? sender=null,TextChangedEventArgs? e=null){
        startRange=endRange=null;BetweenGrid.ItemsSource=null;
        RangeBox.Visibility=Visibility.Collapsed;Strict.IsEnabled=true;
        StartPanel.Children.Clear();EndPanel.Children.Clear();
    }
    Scope MakeRange(Station input,WrapPanel panel,CheckBox only){
        only.Content="严格"+input.Name+"站";only.IsChecked=false;
        Scope scope=new(input,only,panel,new());
        foreach(var x in stations.Values.Where(x=>x==input || expandable && x.Province==input.Province && x.City==input.City)
            .OrderByDescending(x=>x==input).ThenBy(x=>x.Py).ThenBy(x=>x.Code)){
            var box=new CheckBox{Content=duplicateNames.Contains(x.Name)?$"{x.Name} ({x.Code})":x.Name,ToolTip=x.Code,IsChecked=true,Margin=new Thickness(0,3,14,4),VerticalContentAlignment=VerticalAlignment.Center};
            box.Click+=RangeChanged;panel.Children.Add(box);scope.Options.Add(x,box);
        }
        return scope;
    }
    void RangeChanged(object sender,RoutedEventArgs e)=>RefreshRange();
    void RefreshRange(){
        if(startRange is null||endRange is null)return;
        var exact=!expandable||Strict.IsChecked==true;
        var from=startRange.Selected(exact);var to=endRange.Selected(exact);
        List<Row> rows=[];
        foreach(var code in from) foreach(var c in calls.GetValueOrDefault(code,[])){
            var ss=c.Trip.Stops;
            for(int j=c.Index+1;j<ss.Count;j++) if(to.Contains(ss[j].Station.Code))rows.Add(new(c.Trip,ss[c.Index],ss[j]));
        }
        var a=startRange.Input;var b=endRange.Input;
        var startRole=RoleName(StartRole);var endRole=RoleName(EndRole);
        rows=rows.Where(r=>RoleMatches(startRole,RoleAt(r.Trip,r.A))&&RoleMatches(endRole,RoleAt(r.Trip,r.B))).ToList();
        BetweenGrid.ItemsSource=rows.OrderByDescending(r=>r.A.Station==a).ThenByDescending(r=>r.B.Station==b).ThenBy(r=>r.A.Dep%1440).ToArray();
        StatusText.Text=from.Count*to.Count==0?"两端请各选至少一座车站":$"{a.Name} → {b.Name}   /   {rows.Count} 条直达区间   ·   "+(exact?"仅指定两站":$"上车范围 {from.Count} 站，下车范围 {to.Count} 站")+"   ·   单击站名查车站，双击其他位置看车次";
    }
    static bool RoleMatches(string role,string actual)=>role=="不限角色"||role==actual;
    static string RoleName(ComboBox box)=>(box.SelectedItem as ComboBoxItem)?.Content?.ToString()??"不限角色";
    void RoleChanged(object s,SelectionChangedEventArgs e)=>RefreshRange();
    void ProvinceList_SelectionChanged(object s,SelectionChangedEventArgs e){
        CityStationList.ItemsSource=null;
        CityList.ItemsSource=null;
        if(ProvinceList.SelectedItem is not string p||!regions.TryGetValue(p,out var cities))return;
        CityList.ItemsSource=cities;
        StatusText.Text=cities.Count==0?$"{p}：本包尚未收录下辖行政区。":$"{p} · {cities.Count} 个下辖行政区";
    }
    void CityList_SelectionChanged(object s,SelectionChangedEventArgs e){
         if(ProvinceList.SelectedItem is not string p||CityList.SelectedItem is not string c){CityStationList.ItemsSource=null;return;}
        var found=stations.Values.Where(x=>x.Province==p&&x.City==c).OrderBy(x=>x.Name).ToArray();CityStationList.ItemsSource=found;
        if(found.Length==0)StatusText.Text=$"{p} · {c}：当前运行图没有收录该行政区的铁路车站；这是零车站，不代表行政区划缺失。";
        else StatusText.Text=$"{p} · {c}    /    {found.Length} 座车站";
    }
    void CityStationList_Click(object s,SelectionChangedEventArgs e){if(CityStationList.SelectedItem is Station x){CityStationList.SelectedIndex=-1;ShowStation(x);}}
    void SearchStationWeb(object s,RoutedEventArgs e){
        if(Resolve(StationSearch.Text) is Station x)
            Process.Start(new ProcessStartInfo("https://www.baidu.com/s?ie=UTF-8&wd="+Uri.EscapeDataString(x.Name)){UseShellExecute=true});
    }
    void CellClick(object sender,MouseButtonEventArgs e){
        var node=e.OriginalSource as DependencyObject;
        while(node!=null && node is not DataGridCell)node=VisualTreeHelper.GetParent(node);
        if(node is not DataGridCell cell)return;
        var target=StationAt(cell.DataContext,cell.Column.SortMemberPath);
        if(target!=null){e.Handled=true;ShowStation(target);}
        else if(e.ClickCount==2 && cell.DataContext is Row row){e.Handled=true;ShowTrain(row.Trip);}
    }
    static Station? StationAt(object item,string key)=>item switch{
        Row r=>key switch{"OriginSort"=>r.Trip.Stops[0].Station,"DestinationSort"=>r.Trip.Stops[^1].Station,"Station"=>r.A.Station,"ToStation"=>r.B.Station,_=>null},
        TrainRow t when key=="Station"=>t.Stop.Station,_=>null};
    void Tabs_SelectionChanged(object s,SelectionChangedEventArgs e){}
    static string TrainKey(string value){
        var first=value.Split('/')[0].ToUpperInvariant();
        int i=first.Length;while(i>0&&char.IsAsciiDigit(first[i-1]))i--;
        var prefix=first[..i];var rank=prefix switch {"G"=>1,"D"=>2,"C"=>3,"Z"=>4,"T"=>5,"K"=>6,"S"=>7,"Y"=>8,"L"=>9,"N"=>10,"V"=>11,_=>20};
        var digits=first[i..].TrimStart('0');
        return $"{rank:D2}:{prefix}:{digits.Length:D10}:{digits}:{value}";
    }
}
