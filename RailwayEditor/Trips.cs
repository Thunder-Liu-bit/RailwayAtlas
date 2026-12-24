using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Microsoft.Data.Sqlite;

namespace RailwayEditor;

internal class Trips : UserControl
{
    readonly SqliteConnection db;
    readonly Action beforeChange;
    readonly DataGrid table = GridView(true);
    readonly TextBox search = new() { Width=210, Margin=new Thickness(5), VerticalContentAlignment=VerticalAlignment.Center };
    readonly TextBlock status = Label("");
    readonly Dictionary<string,string> names = new(StringComparer.OrdinalIgnoreCase);
    List<Service> services = [];
    record Service(string Id,string Number,string First,string Last,string Leaves,string Arrives,string Duration,int Count);
    record Call(string Code,int? Arr,int? Dep,string Number);
    class Entry
    {
        public int Seq {get;set;}
        public string Code {get;set;}="";
        public string Station {get;set;}="";
        public string Number {get;set;}="";
        public string Arr {get;set;}="";
        public string Dep {get;set;}="";
        public string Dwell {get {try{return Span(Parse(Dep)-Parse(Arr));}catch{return "格式错误";}}}
    }
    static DataGrid GridView(bool readOnly) => new(){AutoGenerateColumns=false,IsReadOnly=readOnly,CanUserAddRows=false,CanUserDeleteRows=false,
        CanUserSortColumns=readOnly,SelectionMode=readOnly?DataGridSelectionMode.Extended:DataGridSelectionMode.Single,
        SelectionUnit=DataGridSelectionUnit.FullRow,HeadersVisibility=DataGridHeadersVisibility.Column,RowHeight=32,Margin=new Thickness(5)};
    static void Col(DataGrid grid,string title,string path,int min=90,bool locked=false) => grid.Columns.Add(new DataGridTextColumn{
        Header=title,Binding=new Binding(path){Mode=grid.IsReadOnly||locked?BindingMode.OneWay:BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged},
        Width=new DataGridLength(min,DataGridLengthUnitType.Star),MinWidth=min,IsReadOnly=locked||grid.IsReadOnly});
    static TextBlock Label(string text)=>new(){Text=text,Margin=new Thickness(6),VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
    static void Add(DockPanel root,UIElement child,Dock side=Dock.Top){DockPanel.SetDock(child,side);root.Children.Add(child);}
    static void Run(Action act){try{act();}catch(Exception ex){MessageBox.Show(ex.Message,"车次编辑",MessageBoxButton.OK,MessageBoxImage.Warning);}}
    static void ButtonOn(Panel panel,string label,Action action){
        var b=new Button{Content=label,Padding=new Thickness(11,5,11,5),Margin=new Thickness(3)};
        b.Click+=(_,_)=>Run(action);panel.Children.Add(b);
    }
    SqliteCommand Command(string sql,params object?[] args){
        var cmd=db.CreateCommand();cmd.CommandText=sql;
        for(int i=0;i<args.Length;i++)cmd.Parameters.AddWithValue("@p"+i,args[i]??DBNull.Value);
        return cmd;
    }
    void Save(Action<SqliteTransaction> write){
        beforeChange();
        using(var tx=db.BeginTransaction()){write(tx);tx.Commit();}
        Reload();
    }
    void Exec(SqliteTransaction tx,string sql,params object?[] args){using var cmd=Command(sql,args);cmd.Transaction=tx;cmd.ExecuteNonQuery();}
    static string Time(int? t)=>t is int m?(m>=1440?$"{m/1440+1} ":"")+$"{m/60%24:00}:{m%60:00}":"";
    static string Span(int? t)=>t is int m?m<0?"时间倒置":$"{m/60}时{m%60:00}分":"—";
    static int? Parse(string text){
        if(string.IsNullOrWhiteSpace(text)||text.Trim()=="—")return null;
        var parts=text.Trim().Replace('：',':').Split(' ',StringSplitOptions.RemoveEmptyEntries);
        var hm=parts[^1].Split(':');int d=1;
        if(parts.Length>2||parts.Length==2&&!int.TryParse(parts[0],out d)||d<1||hm.Length!=2||!int.TryParse(hm[0],out int h)||h<0||h>23||!int.TryParse(hm[1],out int m)||m<0||m>59)
            throw new Exception($"时刻“{text}”无效，请用 09:30 或 2 09:30（第 2 天）。");
        return checked((d-1)*1440+h*60+m);
    }
    static string Number(string raw){
        var s=raw.Trim().ToUpperInvariant();
        if(s.Split('/').Any(n=>n.Length==0||n.Any(char.IsWhiteSpace)))throw new Exception("车次不能为空或包含空白，多号请用 / 分隔。");
        return s;
    }
    static string Kind(string number)=>number[..1];
    static string Full(IEnumerable<string> parts)=>string.Join("/",parts.SelectMany(n=>n.Split('/')).Distinct(StringComparer.OrdinalIgnoreCase));
    static int? Minute(SqliteDataReader r,int i)=>r.IsDBNull(i)?null:r.GetInt32(i);
    public Trips(SqliteConnection db, Action beforeChange){
        this.db=db;this.beforeChange=beforeChange;
        var root=new DockPanel();Content=root;var bar=new WrapPanel();Add(root,bar);Add(root,status,Dock.Bottom);
        bar.Children.Add(Label("车次 / 起讫站"));bar.Children.Add(search);search.TextChanged+=(_,_)=>Filter();
        ButtonOn(bar,"新增",()=>Edit(null,false,false));ButtonOn(bar,"编辑",()=>Edit(One(),false,false));
        ButtonOn(bar,"复制",()=>Edit(One(),true,false));ButtonOn(bar,"生成返程",()=>Edit(One(),true,true));
        ButtonOn(bar,"批量改号",Rename);ButtonOn(bar,"删除选中",Delete);
        Col(table,"车次","Number",140);Col(table,"始发站","First");Col(table,"发车","Leaves");Col(table,"终到站","Last");Col(table,"到达","Arrives");Col(table,"全程历时","Duration",105);Col(table,"站数","Count",60);
        table.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject d && ItemsControl.ContainerFromElement(table,d) is DataGridRow row && row.Item is Service s)Run(()=>Edit(s,false,false));};
        root.Children.Add(table);
        using(var cmd=Command("SELECT code,name FROM station"))using(var r=cmd.ExecuteReader())while(r.Read())names[r.GetString(0)]=r.GetString(1);
        Reload();
    }
    void Reload(){
        using var cmd=Command("""
            SELECT t.id,t.numbers,a.code,b.code,a.dep,b.arr,(SELECT count(*) FROM stop WHERE id=t.id)
            FROM trip t LEFT JOIN stop a ON a.id=t.id AND a.seq=0
            LEFT JOIN stop b ON b.id=t.id AND b.seq=(SELECT max(seq) FROM stop WHERE id=t.id)
            ORDER BY t.numbers,t.id
            """);
        using var r=cmd.ExecuteReader();services=[];
        while(r.Read()){
            int? leave=Minute(r,4),arrive=Minute(r,5);
            services.Add(new(r.GetString(0),r.GetString(1),names.GetValueOrDefault(r[2].ToString()!,"—"),names.GetValueOrDefault(r[3].ToString()!,"—"),Time(leave),Time(arrive),Span(arrive-leave),r.GetInt32(6)));
        }
        Filter();
    }
    void Filter(){
        var q=search.Text.Trim();var rows=services.Where(s=>s.Number.Contains(q,StringComparison.OrdinalIgnoreCase)||s.First.Contains(q)||s.Last.Contains(q)).ToList();
        table.ItemsSource=rows;status.Text=$"显示 {rows.Count:N0} / {services.Count:N0} 趟　·　双击编辑，Ctrl / Shift 多选　·　跨日时刻前的数字表示第几天";
    }
    Service[] Selected()=>table.SelectedItems.Count>0?table.SelectedItems.Cast<Service>().ToArray():throw new Exception("请先选择车次。");
    Service One()=>Selected() is [var s]?s:throw new Exception("请只选一趟车。");
    void Delete(){
        var rows=Selected();if(MessageBox.Show($"删除选中的 {rows.Length} 趟车及其停站记录？","确认删除",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
        Save(tx=>{foreach(var s in rows){Exec(tx,"DELETE FROM stop WHERE id=@p0",s.Id);Exec(tx,"DELETE FROM trip WHERE id=@p0",s.Id);}});
    }
    Window Dialog(string title,double width,double height,UIElement body)=>new(){Owner=Window.GetWindow(this),Title=title,Width=Math.Min(width,SystemParameters.WorkArea.Width),Height=Math.Min(height,SystemParameters.WorkArea.Height),WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=body,FontSize=14};
    void Rename(){
        var rows=Selected();var root=new DockPanel{Margin=new Thickness(12)};var win=Dialog("批量改号",580,500,root);
        Add(root,Label($"仅影响所选 {rows.Length} 趟车。每行一个旧号与新号，空格分隔；按原号同时替换，同步各站换号。"));
        var box=new TextBox{AcceptsReturn=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Text=string.Join(Environment.NewLine,rows.SelectMany(s=>s.Number.Split('/')).Distinct().Select(n=>n+"    "+n))};
        var bar=new WrapPanel();Add(root,bar,Dock.Bottom);root.Children.Add(box);
        ButtonOn(bar,"应用改号",()=>{
            Dictionary<string,string> map=new(StringComparer.OrdinalIgnoreCase);
            foreach(var line in box.Text.Split('\n',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries)){
                var pair=line.Split((char[]?)null,StringSplitOptions.RemoveEmptyEntries);
                if(pair.Length!=2||line.Contains('/')||!map.TryAdd(Number(pair[0]),Number(pair[1])))throw new Exception("格式不正确或旧号重复："+line);
            }
            string Replace(string raw)=>Full(raw.Split('/').Select(n=>map.GetValueOrDefault(n,n)));
            var changes=rows.Where(s=>Replace(s.Number)!=s.Number).Select(s=>(s,stops:Load(s.Id))).ToArray();
            if(changes.Length==0)throw new Exception("没有车次号变化。");
            Save(tx=>{foreach(var (s,stops) in changes)Store(tx,s.Id,Replace(s.Number),stops.Select(z=>z with{Number=Replace(z.Number)}).ToList());});win.Close();
        });win.ShowDialog();
    }
    List<Call> Load(string id){
        using var cmd=Command("SELECT code,arr,dep,number FROM stop WHERE id=@p0 ORDER BY seq",id);using var r=cmd.ExecuteReader();List<Call> list=[];
        while(r.Read())list.Add(new(r.GetString(0),Minute(r,1),Minute(r,2),r.GetString(3)));return list;
    }
    void Store(SqliteTransaction tx,string id,string number,List<Call> list){
        Exec(tx,"INSERT INTO trip(id,numbers,kind) VALUES(@p0,@p1,@p2) ON CONFLICT(id) DO UPDATE SET numbers=excluded.numbers,kind=excluded.kind",id,number,Kind(number));
        Exec(tx,"DELETE FROM stop WHERE id=@p0",id);
        for(int i=0;i<list.Count;i++){var z=list[i];Exec(tx,"INSERT INTO stop(id,seq,code,arr,dep,number) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)",id,i,z.Code,z.Arr,z.Dep,z.Number);}
    }
    static void Validate(List<Call> list){
        if(list.Count<2)throw new Exception("完整车次至少需要两个站。");
        int prev=-1;
        for(int i=0;i<list.Count;i++){
            var z=list[i];if((i==0)!=(z.Arr==null)||(i==list.Count-1)!=(z.Dep==null))throw new Exception($"第 {i+1} 站：仅始发站到达、终到站发车应留空，其余时刻必填。");
            foreach(var t in new[]{z.Arr,z.Dep})if(t is int v){if(v<prev)throw new Exception($"第 {i+1} 站时间倒置，请检查跨日标记。");prev=v;}
        }
    }
    static List<Call> Reverse(List<Call> list){
        Validate(list);int last=list[^1].Arr!.Value,first=list[0].Dep!.Value;
        int? Mirror(int? value)=>checked(first+(last-value));
        return list.AsEnumerable().Reverse().Select(z=>new Call(z.Code,Mirror(z.Dep),Mirror(z.Arr),z.Number)).ToList();
    }
    internal static void SelfTest(SqliteConnection db){
        int backups=0;
        var editor=new Trips(db,()=>backups++);
        string id=Guid.NewGuid().ToString("N");
        var codes=editor.names.Keys.Take(3).ToArray();
        if(codes.Length!=3||editor.services.Count!=0)throw new Exception("车次自测需要至少三个车站和空车次表。");
        List<Call> stops=[new(codes[0],null,Parse("23:40"),"Z114"),new(codes[1],Parse("2 00:10"),Parse("2 00:16"),"Z111"),new(codes[2],Parse("2 01:00"),null,"Z111")];
        Validate(stops);
        try{
            editor.Save(tx=>editor.Store(tx,id,Full(stops.Select(z=>z.Number)),stops));
            editor.search.Text="z111";
            var saved=editor.Load(id);
            if(editor.table.Items.Count!=1||editor.table.Items[0] is not Service s||s.Number!="Z114/Z111"||s.Arrives!="2 01:00"||s.Duration!="1时20分"||!saved.SequenceEqual(stops))throw new Exception("车次保存、换号或跨日检索异常。");
            var back=Reverse(saved);Validate(back);
            if(back[0].Code!=codes[2]||back[1].Arr!=1464||back[1].Dep!=1470||!Reverse(back).SequenceEqual(saved))throw new Exception("返程区间运行时间异常。");
            back[1]=back[1] with{Number="Z111/Z114"};
            editor.Save(tx=>editor.Store(tx,id,Full(back.Select(z=>z.Number)),back));
            RailwayShared.Store.RequireValid(db);
            if(backups!=2||editor.services.Single().Number!="Z111/Z114"||!editor.Load(id).SequenceEqual(back))throw new Exception("返程换号或备份回调异常。");
        }finally{
            editor.Save(tx=>{editor.Exec(tx,"DELETE FROM stop WHERE id=@p0",id);editor.Exec(tx,"DELETE FROM trip WHERE id=@p0",id);});
        }
        if(editor.services.Count!=0||editor.Load(id).Count!=0)throw new Exception("车次自测清理异常。");
    }
    void Edit(Service? src,bool copy,bool reverse){
        var id=src==null||copy?Guid.NewGuid().ToString("N"):src.Id;
        var calls=src==null?new List<Call>():Load(src.Id);if(reverse)calls=Reverse(calls);
        var root=new DockPanel{Margin=new Thickness(12)};var win=Dialog(reverse?"生成返程 · 请核对车次及换号":copy?"复制为新车次":src==null?"新增车次":"编辑 "+src.Number,1000,680,root);
        var title=new WrapPanel();Add(root,title);var actions=new WrapPanel();Add(root,actions);var ops=new WrapPanel();Add(root,ops);
        var foot=new WrapPanel();Add(root,foot,Dock.Bottom);
        var info=Label("");Add(root,info,Dock.Bottom);
        var grid=GridView(false);root.Children.Add(grid);
        Col(grid,"站序","Seq",55,true);Col(grid,"站名 / 电报码（可改）","Code",160);Col(grid,"匹配站名","Station",105,true);Col(grid,"当前车次","Number",115);Col(grid,"到达","Arr",110);Col(grid,"发车","Dep",110);Col(grid,"停留","Dwell",85,true);
        var data=calls.Select(c=>new Entry{Code=c.Code,Arr=Time(c.Arr),Dep=Time(c.Dep),Number=c.Number}).ToList();grid.ItemsSource=data;
        var number=new TextBox{Width=185,Margin=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center,Text=reverse?Full(data.Select(x=>x.Number)):src?.Number??""};
        var initialNumber=number.Text;
        var initialStops=data.Select(x=>(x.Code,x.Number,x.Arr,x.Dep)).ToArray();
        bool saved=false;
        win.Closing+=(_,e)=>{
            if(saved)return;
            if(number.Text==initialNumber&&initialStops.SequenceEqual(data.Select(x=>(x.Code,x.Number,x.Arr,x.Dep))))return;
            e.Cancel=MessageBox.Show(win,"尚有未保存的车次修改。放弃修改并关闭？","车次编辑",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes;
        };
        title.Children.Add(Label("全程车次"));title.Children.Add(number);
        title.Children.Add(Label("时刻如 08:15，次日用 2 08:15。始发到达、终到发车留空。"));
        string Resolve(string input){
            var q=input.Trim();if(q.Length==0)return "";
            if(names.TryGetValue(q,out _) && q==q.ToUpperInvariant() && names.Keys.Contains(q,StringComparer.Ordinal))return q;
            if(names.ContainsKey(q))return names.Keys.First(k=>k.Equals(q,StringComparison.OrdinalIgnoreCase));
            var hits=names.Where(x=>x.Value==q).Take(2).ToArray();return hits.Length==1?hits[0].Key:"";
        }
        void Commit(){if(!grid.CommitEdit(DataGridEditingUnit.Cell,true)||!grid.CommitEdit(DataGridEditingUnit.Row,true))throw new Exception("请完成单元格编辑。");}
        int Index()=>grid.SelectedIndex>=0?grid.SelectedIndex:throw new Exception("请先选中一行。");
        void Update(int index=-1){
            for(int i=0;i<data.Count;i++){var x=data[i];x.Seq=i+1;x.Station=names.GetValueOrDefault(Resolve(x.Code),"未匹配");}
            grid.Items.Refresh();if(index>=0&&index<data.Count){grid.SelectedIndex=index;grid.ScrollIntoView(data[index]);}
            string duration="—";try{if(data.Count>=2)duration=Span(Parse(data[^1].Arr)-Parse(data[0].Dep));}catch{duration="时刻格式错误";}
            info.Text=$"共 {data.Count} 站　·　全程 {duration}　·　双击单元格编辑。重排后请核对首末站时刻。";
        }
        Update();grid.CellEditEnding+=(_,e)=>{
            if(e.EditAction==DataGridEditAction.Commit && e.Column==grid.Columns[3])number.Text=Full(data.Select(x=>x.Number));
            grid.Dispatcher.BeginInvoke(new Action(()=>{
                if(grid.Items is System.ComponentModel.IEditableCollectionView view && !view.IsEditingItem && !view.IsAddingNew)Update(grid.SelectedIndex);
            }));
        };
        void Insert(int i){var n=i>0?data[i-1].Number:number.Text.Split('/')[0];data.Insert(i,new Entry{Number=n});Update(i);grid.CurrentCell=new DataGridCellInfo(data[i],grid.Columns[1]);grid.Focus();grid.BeginEdit();}
        void Move(int step){Commit();int i=Index(),j=i+step;if(j<0||j>=data.Count)return;(data[i],data[j])=(data[j],data[i]);Update(j);}
        ButtonOn(actions,"追加站",()=>{Commit();Insert(data.Count);});ButtonOn(actions,"前插站",()=>{Commit();Insert(Index());});
        ButtonOn(actions,"移除站",()=>{Commit();int i=Index();data.RemoveAt(i);Update(Math.Min(i,data.Count-1));});ButtonOn(actions,"上移",()=>Move(-1));ButtonOn(actions,"下移",()=>Move(1));
        var next=new TextBox{Width=100,Margin=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center};actions.Children.Add(next);
        ButtonOn(actions,"从本站起换号",()=>{
            Commit();int i=Index();string old=data[i].Number,n=Number(next.Text);
            for(;i<data.Count&&data[i].Number==old;i++)data[i].Number=n;
            number.Text=Full(data.Select(x=>x.Number));Update(grid.SelectedIndex);
        });
        ButtonOn(actions,"按各站生成总号",()=>{Commit();number.Text=Full(data.Select(x=>x.Number));});
        var shift=new TextBox{Width=75,Text="10",Margin=new Thickness(4),VerticalContentAlignment=VerticalAlignment.Center};ops.Children.Add(Label("调整分钟（可负）"));ops.Children.Add(shift);
        void Shift(bool all){
            Commit();if(!int.TryParse(shift.Text,out int offset))throw new Exception("请输入整数分钟。");
            var part=data.Skip(all?0:Index()).Select(x=>(x,a:checked(Parse(x.Arr)+offset),b:checked(Parse(x.Dep)+offset))).ToArray();
            if(part.Any(z=>z.a<0||z.b<0))throw new Exception("平移后早于第 1 天 00:00，请调整分钟数。");
            foreach(var (x,a,b) in part){x.Arr=Time(a);x.Dep=Time(b);}Update(grid.SelectedIndex);
        }
        ButtonOn(ops,"整趟平移",()=>Shift(true));ButtonOn(ops,"从本站起平移",()=>Shift(false));
        ops.Children.Add(Label("修改全程车次可按 / 的顺序同步改号。"));
        void Finish(bool draft){
            Commit();string n=Number(number.Text);var tokens=n.Split('/');
            if(tokens.Distinct().Count()!=tokens.Length)throw new Exception("全程车次请按首次出现的顺序填写，每个号码仅列一次。");
            var orig=data.Select(x=>string.IsNullOrWhiteSpace(x.Number)?tokens[0]:Number(x.Number)).ToArray();
            var old=Full(orig).Split('/');
            if(data.Count>0&&old.Length!=tokens.Length)throw new Exception("全程车次数与各站不一致。请先设置换号，或按各站生成总号。");
            List<Call> result=[];
            for(int i=0;i<data.Count;i++){
                var x=data[i];string code=Resolve(x.Code);if(code=="")throw new Exception($"第 {i+1} 站未找到或重名，请输入电报码。");
                string mapped=string.Join("/",orig[i].Split('/').Select(a=>tokens[Array.IndexOf(old,a)]));
                result.Add(new(code,Parse(x.Arr),Parse(x.Dep),mapped));
            }
            if(!draft)Validate(result);
            if(services.Any(s=>s.Id!=id&&s.Number==n)&&MessageBox.Show(win,"已有相同车次号，仍要单独保存？","同号提醒",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            Save(tx=>Store(tx,id,n,result));saved=true;win.DialogResult=true;
        }
        ButtonOn(foot,"检查并保存",()=>Finish(false));ButtonOn(foot,"保存草稿（允许缺站缺时）",()=>Finish(true));ButtonOn(foot,"取消",()=>win.Close());
        win.ShowDialog();
    }
}
