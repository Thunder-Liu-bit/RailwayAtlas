using Microsoft.Data.Sqlite;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace RailwayEditor;

internal sealed class Geography : UserControl
{
    record Area(string Province,string City) {
        public override string ToString()=>Province+"  /  "+City;
    }
    record Station(string Code,string Name,string Py,string Short,string Province,string City,int Count){
        public override string ToString()=>$"{Name}  ·  {Code}  ·  {Province}/{City}";
    }
    readonly SqliteConnection db;
    readonly Action before;
    readonly bool regions;
    readonly TreeView tree=new(){MinWidth=200,Margin=new Thickness(0,4,10,4)};
    readonly DataGrid grid=new(){IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,AutoGenerateColumns=false};
    readonly TextBox search=new(){Width=200,Margin=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center};
    readonly TextBlock summary=new(){Margin=new Thickness(4,8,4,8)};
    List<Station> stations=[];
    List<Area> cities=[];
    List<string> provinces=[];
    Area? SelectedArea=>(tree.SelectedItem as TreeViewItem)?.Tag as Area;
    Area Place=>SelectedArea??throw new Exception("请先选择左侧的省级单位或城市。");
    Station Selected=>grid.SelectedItem as Station??throw new Exception("请先选择车站。");
    SqliteCommand Cmd(string sql,params object?[] args){
        var c=db.CreateCommand(); c.CommandText=sql;
        for(int i=0;i<args.Length;i++)c.Parameters.AddWithValue("$"+i,args[i]??DBNull.Value);
        return c;
    }
    List<T> Read<T>(string sql,Func<SqliteDataReader,T> parse,params object?[] args){
        using var cmd=Cmd(sql,args);using var r=cmd.ExecuteReader();List<T> result=[];while(r.Read())result.Add(parse(r));return result;
    }
    void Run(string sql,params object?[] args){using var c=Cmd(sql,args);c.ExecuteNonQuery();}
    void Save(Action action,Area? focus=null){
        before();
        // Explicit SQL transaction keeps all dependent changes, including station references, atomic.
        Run("BEGIN IMMEDIATE");
        try{action();Run("COMMIT");}catch{Run("ROLLBACK");throw;}
        Reload(focus??SelectedArea);
    }
    static void Add(Panel bar,string title,Action action){var b=new Button{Content=title};b.Click+=(_,_)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"基础资料",MessageBoxButton.OK,MessageBoxImage.Warning);}};bar.Children.Add(b);}
    static bool Confirm(string text)=>MessageBox.Show(text,"确认修改",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
    static void DockAt(DockPanel p,UIElement child,Dock side=Dock.Top){DockPanel.SetDock(child,side);p.Children.Add(child);}
    public Geography(SqliteConnection db,Action beforeChange,bool regions){
        this.db=db;before=beforeChange;this.regions=regions;var root=new DockPanel();Content=root;
        if(regions){
            var bar=new WrapPanel();DockAt(root,bar);
            Add(bar,"新增省级单位",()=>EditProvince(null));Add(bar,"新增城市 / 州",()=>EditCity(null));
            Add(bar,"改名 / 调整隶属",()=>{if(Place.City=="")EditProvince(Place.Province);else EditCity(Place);});
            Add(bar,"迁移下辖车站",MoveAll);Add(bar,"删除区划",DeleteArea);
        }
        var tools=new WrapPanel();DockAt(root,tools);tools.Children.Add(new TextBlock{Text="筛选",VerticalAlignment=VerticalAlignment.Center});tools.Children.Add(search);
        search.TextChanged+=(_,_)=>Filter();Add(tools,"新增车站",()=>EditStation(null));Add(tools,"编辑 / 迁移",()=>EditStation(Selected));Add(tools,"关联车次",()=>References(Selected));Add(tools,"删除车站",DeleteStation);
        DockAt(root,summary,Dock.Bottom);
        if(regions){tree.Width=248;tree.SelectedItemChanged+=(_,_)=>Filter();DockAt(root,tree,Dock.Left);}
        foreach(var (h,k,w) in new[]{("站名","Name",105),("电报码","Code",74),("省级单位","Province",95),("城市 / 州","City",135),("全拼","Py",115),("简拼","Short",68),("车次","Count",60)})
            grid.Columns.Add(new DataGridTextColumn{Header=h,Binding=new Binding(k),MinWidth=w,Width=new DataGridLength(w,DataGridLengthUnitType.Star)});
        grid.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject el && ItemsControl.ContainerFromElement(grid,el) is DataGridRow row && row.Item is Station s)EditStation(s);};
        root.Children.Add(grid);Reload();
    }
    void Reload(Area? focus=null){
        provinces=Read("select province from admin_province order by province",r=>r.GetString(0));
        cities=Read("select province,city from admin_city order by province,city",r=>new Area(r.GetString(0),r.GetString(1)));
        stations=Read("select code,name,py,short,province,city,(select count(distinct id) from stop where stop.code=station.code) from station order by name,code",r=>new Station(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),r.GetString(5),r.GetInt32(6)));
        if(regions){
            tree.Items.Clear();var all=new TreeViewItem{Header="全部行政区划",Padding=new Thickness(4)};tree.Items.Add(all);TreeViewItem selected=all;
            foreach(var p in provinces){
                var node=new TreeViewItem{Header=p,Tag=new Area(p,""),Padding=new Thickness(4),IsExpanded=focus?.Province==p};tree.Items.Add(node);
                if(focus?.Province==p)selected=node;
                foreach(var a in cities.Where(a=>a.Province==p)){
                    var child=new TreeViewItem{Header=a.City,Tag=a,Padding=new Thickness(3)};node.Items.Add(child);if(a==focus)selected=child;
                }
            }
            selected.IsSelected=true;selected.BringIntoView();
        }
        Filter();
    }
    static bool In(Station s,Area a)=>s.Province==a.Province&&(a.City==""||s.City==a.City);
    void Filter(){
        var a=SelectedArea;var q=search.Text.Trim();var list=stations.Where(s=>(a==null||In(s,a))&&(q.Length==0||new[]{s.Code,s.Name,s.Py,s.Short,s.Province,s.City}.Any(v=>v.Contains(q,StringComparison.OrdinalIgnoreCase)))).ToList();
        grid.ItemsSource=list;summary.Text=$"{provinces.Count} 个省级单位  ·  {cities.Count} 个城市或地区  ·  当前显示 {list.Count} / {stations.Count} 座车站  ·  双击车站编辑";
    }
    sealed class Form : Window {
        readonly StackPanel panel=new(){Margin=new Thickness(18)};
        public Form(Geography owner,string title){Owner=GetWindow(owner);Title=title;WindowStartupLocation=WindowStartupLocation.CenterOwner;Width=510;MaxHeight=SystemParameters.WorkArea.Height;SizeToContent=SizeToContent.Height;Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};FontSize=14;}
        public void Note(string s)=>panel.Children.Add(new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,6,0,5)});
        public TextBox Field(string label,string value){Note(label);var t=new TextBox{Text=value,Padding=new Thickness(5)};panel.Children.Add(t);return t;}
        public ComboBox Choice<T>(string label,List<T> values,T? selected) where T:class {
            Note(label);var c=new ComboBox{ItemsSource=values,SelectedItem=selected,IsTextSearchEnabled=true,MaxDropDownHeight=300,Padding=new Thickness(6),IsEditable=true,IsReadOnly=false};panel.Children.Add(c);return c;
        }
        public void Accept(string text,Action action){var bar=new WrapPanel{Margin=new Thickness(0,15,0,0)};panel.Children.Add(bar);Add(bar,text,()=>{action();DialogResult=true;});var cancel=new Button{Content="取消",IsCancel=true};bar.Children.Add(cancel);}
        public void List(string[] items){panel.Children.Add(new ListBox{ItemsSource=items,Height=180});}
    }
    static T Get<T>(ComboBox c) where T:class=>c.SelectedItem as T??throw new Exception("请从下拉列表中选择有效项目。");
    static string Required(TextBox b)=>b.Text.Trim().Length>0?b.Text.Trim():throw new Exception("必填信息不能为空。");
    void EditProvince(string? old){
        var f=new Form(this,old==null?"新增省级单位":"修改省级单位");var field=f.Field("名称（可创建没有城市的省级单位）",old??"");
        f.Accept("保存",()=>{string name=Required(field);Save(()=>{
            if(old==null)Run("insert into admin_province values($0)",name);
            else RenameProvince(old,name);
        },new(name,""));});f.ShowDialog();
    }
    void RenameProvince(string old,string name){
        Run("update admin_province set province=$0 where province=$1;update admin_city set province=$0 where province=$1;update station set province=$0 where province=$1",name,old);
    }
    void ChangeCity(Area old,Area to){
        Run("update admin_city set province=$0,city=$1 where province=$2 and city=$3;update station set province=$0,city=$1 where province=$2 and city=$3",to.Province,to.City,old.Province,old.City);
    }
    void EditCity(Area? old){
        if(provinces.Count==0)throw new Exception("请先新增省级单位。");
        var f=new Form(this,old==null?"新增城市或地区":"修改城市或地区");var province=f.Choice("所属省级单位",provinces,old?.Province??SelectedArea?.Province);var field=f.Field("城市、自治州、地区、盟或直属单位名称",old?.City??"");
        if(old!=null)f.Note("下辖的全部车站将同步更新。不会因没有车站而删除区划。");
        f.Accept("保存",()=>{Area a=new(Get<string>(province),Required(field));Save(()=>{if(old==null)Run("insert into admin_city values($0,$1)",a.Province,a.City);else ChangeCity(old,a);},a);});f.ShowDialog();
    }
    void MoveAll(){
        var a=Place;int n=stations.Count(s=>In(s,a));if(n==0)throw new Exception("该区划没有车站。");
        var f=new Form(this,"批量迁移下辖车站");var to=f.Choice($"将 {a} 下全部 {n} 座车站迁往（原区划保留）",cities,null);
        f.Accept("迁移",()=>{var b=Get<Area>(to);if(!Confirm($"确认将 {n} 座车站迁往 {b}？"))throw new Exception("已取消迁移。");Save(()=>Run("update station set province=$0,city=$1 where province=$2 and ($3='' or city=$3)",b.Province,b.City,a.Province,a.City),b);});f.ShowDialog();
    }
    void DeleteArea(){
        var a=Place;if(stations.Any(s=>In(s,a)))throw new Exception("仍有下辖车站，请先迁移车站。");
        if(a.City==""&&cities.Any(c=>c.Province==a.Province))throw new Exception("仍有下辖城市，请先调整隶属或逐项删除。");
        if(Confirm($"确定删除 {a}？"))Save(()=>{if(a.City=="")Run("delete from admin_province where province=$0",a.Province);else Run("delete from admin_city where province=$0 and city=$1",a.Province,a.City);});
    }
    void WriteStation(string? old,Station s){
        if(stations.Any(v=>v.Code!=old&&v.Code.Equals(s.Code,StringComparison.OrdinalIgnoreCase)))throw new Exception("电报码已存在。");
        if(old==null)Run("insert into station(code,name,py,short,province,city) values($0,$1,$2,$3,$4,$5)",s.Code,s.Name,s.Py,s.Short,s.Province,s.City);
        else {
            Run("pragma defer_foreign_keys=ON");
            Run("update station set code=$0,name=$1,py=$2,short=$3,province=$4,city=$5 where code=$6",s.Code,s.Name,s.Py,s.Short,s.Province,s.City,old);
            if(old!=s.Code)Run("update stop set code=$0 where code=$1",s.Code,old);
        }
    }
    void EditStation(Station? s){
        if(cities.Count==0){MessageBox.Show("请先在行政区划页建立省级单位和城市。");return;}
        var f=new Form(this,s==null?"新增车站":"编辑车站 · "+s.Name);var name=f.Field("站名 *",s?.Name??"");var code=f.Field("电报码 *（唯一，修改后同步所有停站）",s?.Code??"");var py=f.Field("全拼",s?.Py??"");var shortName=f.Field("简拼",s?.Short??"");
        var area=f.Choice("所属省级单位 / 城市 *",cities,s==null?SelectedArea:new Area(s.Province,s.City));
        f.Accept("保存车站",()=>{var a=Get<Area>(area);var c=Required(code);if(c.Any(char.IsWhiteSpace))throw new Exception("电报码不能包含空格。");
            Station updated=new(c,Required(name),py.Text.Trim(),shortName.Text.Trim(),a.Province,a.City,0);
            Save(()=>WriteStation(s?.Code,updated),a);grid.SelectedItem=stations.First(x=>x.Code==c);if(grid.SelectedItem!=null)grid.ScrollIntoView(grid.SelectedItem);
        });f.ShowDialog();
    }
    string[] Related(string code)=>Read("select distinct t.numbers,t.id from trip t join stop s on s.id=t.id where s.code=$0 order by t.numbers",r=>r.GetString(0)+"    ·    "+r.GetString(1),code).ToArray();
    void References(Station s){var f=new Form(this,"关联车次");f.Note($"{s}，共 {s.Count} 趟");f.List(Related(s.Code));f.ShowDialog();}
    void DeleteStation(){
        var s=Selected;if(s.Count==0){if(Confirm("删除车站 "+s+"？"))Save(()=>Run("delete from station where code=$0",s.Code));return;}
        var f=new Form(this,"车站仍被引用");f.Note($"{s} 被 {s.Count} 趟列车引用，影响范围如下：");f.List(Related(s.Code));
        var replacement=f.Choice("替换为以下车站后删除原站（可输入站名匹配）",stations.Where(t=>t.Code!=s.Code).ToList(),null);
        f.Accept("替换并删除",()=>{var to=Get<Station>(replacement);Save(()=>Remove(s.Code,to.Code));});
        f.Accept("从相关车次移除此站并删除",()=>{if(!Confirm("移除所有经过该站的停站记录？任何车次不足两站时取消整批操作。"))throw new Exception("操作已取消。");Save(()=>Remove(s.Code,null));});f.ShowDialog();
    }
    void Remove(string code,string? replacement){
        if(replacement!=null)Run("update stop set code=$0 where code=$1",replacement,code);
        else foreach(var id in Read("select distinct id from stop where code=$0",r=>r.GetString(0),code)){
            var keep=Read("select code,arr,dep,number from stop where id=$0 and code<>$1 order by seq",r=>(code:r.GetString(0),arr:r[1],dep:r[2],num:r.GetString(3)),id,code);
            if(keep.Count<2)throw new Exception($"运行编号 {id} 移除后不足两站，已撤销整批操作。请先编辑车次或选择替换站。");
            Run("delete from stop where id=$0",id);
            for(int i=0;i<keep.Count;i++){var z=keep[i];Run("insert into stop(id,seq,code,arr,dep,number) values($0,$1,$2,$3,$4,$5)",id,i,z.code,i==0?null:z.arr,i==keep.Count-1?null:z.dep,z.num);}
            var n=string.Join('/',keep.SelectMany(z=>z.num.Split('/')).Distinct());Run("update trip set numbers=$0,kind=case when numbers=$0 then kind else substr($0,1,1) end where id=$1",n,id);
        }
        Run("delete from station where code=$0",code);
    }
    internal static void SelfTest(SqliteConnection source){
        using var db=Store.Open(":memory:",true,true);source.BackupDatabase(db);
        var g=new Geography(db,()=>{},true);
        g.Save(()=>{g.Run("insert into admin_province values('示例省');insert into admin_city values('示例省','市甲')");
            foreach(var c in new[]{"_A","_B","_C","_D"})g.WriteStation(null,new(c,c,"","","示例省","市甲",0));
            g.Run("insert into trip values('demo','V2/N1','V');insert into stop values('demo',0,'_A',null,1,'V2'),('demo',1,'_B',5,7,'N1'),('demo',2,'_C',10,null,'N1')");});
        g.Save(()=>{g.RenameProvince("示例省","示例区");g.ChangeCity(new("示例区","市甲"),new("示例区","市乙"));});
        g.Save(()=>g.WriteStation("_A",new("_X","更名站","","","示例区","市乙",1)));
        if(g.Related("_X").Length!=1)throw new Exception("电报码迁移失败");
        g.Save(()=>g.Remove("_C","_D"));g.Save(()=>g.Remove("_X",null));Store.RequireValid(db);
        if(Store.Value(db,"select numbers from trip")!="N1")throw new Exception("移除首站后车次串有误");
        bool rejected=false;try{g.Save(()=>g.Remove("_D",null));}catch(Exception ex) when(ex.Message.Contains("不足两站")){rejected=true;}
        if(!rejected||g.Related("_D").Length!=1)throw new Exception("删除引用车站未回滚");
    }
}
