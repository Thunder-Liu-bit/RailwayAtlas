using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace RailwayEditor;

public partial class MainWindow : Window
{
    Workshop? work;
    Workshop Current=>work??throw new InvalidOperationException("请先新建或打开草稿。");
    bool busy;
    const string Draft="工作草稿", Custom="玩家创作";
    static readonly (string Dir,string Name)[] sections=[("data","内置"),("data/builtin","内置"),("data/custom",Custom),("data/downloaded","GTFS"),("data/imported","外部导入"),("workspace",Draft),("backups/manual","手动备份"),("backups/auto","自动备份")];
    record Item(string Path,string Source,string Title,string Author,string Version,string Date,string Note,long? Stations,long? Trips,DateTime Updated);
    static Item Inspect(string path,string source)
    {
        var stamp=File.GetLastWriteTime(path);
        try {
            using var db=Store.Open(path); using var cmd=db.CreateCommand();cmd.CommandText="select * from meta";
            using var r=cmd.ExecuteReader();if(!r.Read())throw new InvalidDataException("缺少标题");
            string Col(string name)=>Enumerable.Range(0,r.FieldCount).Any(i=>r.GetName(i)==name)?r[name].ToString()??"":"";
            return new(path,source,Col("title"),Col("author"),Col("version"),Col("date"),Col("description"),long.Parse(Store.Value(db,"select count(*) from station")),long.Parse(Store.Value(db,"select count(*) from trip")),stamp);
        } catch(Exception ex) {return new(path,source,"无法读取 · "+Path.GetFileName(path),"","","",ex.Message,null,null,stamp);}
    }
    public MainWindow()
    {
        InitializeComponent();
        Width=Math.Min(Width,SystemParameters.WorkArea.Width); Height=Math.Min(Height,SystemParameters.WorkArea.Height);
        Closing+=(_,e)=>{if(busy)e.Cancel=true;}; Closed+=(_,_)=>work?.Dispose();
        InputBindings.Add(new KeyBinding(new RoutedCommand(),Key.S,ModifierKeys.Control));
        CommandBindings.Add(new CommandBinding(InputBindings[0].Command!,Save,(_,e)=>e.CanExecute=work!=null&&!busy));
        UpdateHeader();Nav.SelectedIndex=0;
    }
    void UpdateHeader(){
        Actions.Visibility=work==null?Visibility.Collapsed:Visibility.Visible;
        Caption.Text=work==null?"独立存档 · 从空白世界或已有运行图开始":"草稿  /  "+work.Title;
        foreach(ListBoxItem item in Nav.Items)item.IsEnabled=item==Nav.Items[0]||work!=null;
    }
    void Use(Workshop next){var old=work;work=next;old?.Dispose();UpdateHeader();Nav.SelectedIndex=1;Status.Text="修改在确认后自动写入草稿。发布前不会改变正式运行图。";}
    void Error(Exception ex)=>MessageBox.Show(this,ex.Message,"未完成操作",MessageBoxButton.OK,MessageBoxImage.Warning);
    void Do(Action action){try{action();}catch(Exception ex){Error(ex);}}
    bool Confirm(string text)=>MessageBox.Show(this,text,"运行图工坊",MessageBoxButton.OKCancel,MessageBoxImage.Question,MessageBoxResult.Cancel)==MessageBoxResult.OK;
    static TextBlock Hint(string text)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,10),Foreground=Brushes.DarkSlateGray};
    Button Add(Panel parent,string text,Action action,bool primary=false){var b=new Button{Content=text};if(primary)b.Style=(Style)FindResource("Primary");b.Click+=(_,_)=>Do(action);parent.Children.Add(b);return b;}
    static void Put(DockPanel root,UIElement child,Dock dock=Dock.Top){DockPanel.SetDock(child,dock);root.Children.Add(child);}
    void Navigate(object sender,SelectionChangedEventArgs e)=>Do(()=>{
        Heading.Text=((ListBoxItem)Nav.SelectedItem).Content.ToString();Body.Content=null;
        Body.Content=Nav.SelectedIndex switch{0=>Library(),1=>Overview(),2=>new Geography(Current.Db,Current.BeforeChange,true),3=>new Geography(Current.Db,Current.BeforeChange,false),4=>new Trips(Current.Db,Current.BeforeChange),_=>Csv()};
    });
    void RefreshLibrary(){Body.Content=Library();}
    internal void TestNavigation(string file){
        Use(Workshop.Resume(file));
        for(int i=1;i<Nav.Items.Count;i++){
            Nav.SelectedIndex=i;
            Measure(new Size(1080,720));Arrange(new Rect(0,0,1080,720));UpdateLayout();
            if(Body.Content==null) throw new InvalidOperationException("页面初始化失败："+Heading.Text);
        }
        Nav.SelectedIndex=0;Current.Dispose();work=null;UpdateHeader();
    }
    UIElement Library(){
        var root=new DockPanel();var bar=new WrapPanel();Put(root,bar);
        var grid=new DataGrid{IsReadOnly=true,SelectionMode=DataGridSelectionMode.Single,AutoGenerateColumns=false,Margin=new Thickness(0,8,0,8)};
        Item Pick()=>grid.SelectedItem as Item??throw new InvalidOperationException("请在列表中选择一份数据包。");
        void OpenItem(){
            var it=Pick(); if(it.Path==work?.FileName){Nav.SelectedIndex=1;return;}
            if(it.Source==Draft)Use(Workshop.Resume(it.Path));
            else if(it.Source==Custom)Use(Workshop.Create(it.Path,editCustom:true));
            else if(Confirm($"从「{it.Title}」创建独立草稿？\n原件将保持不变。")) Use(Workshop.Create(it.Path));
        }
        Add(bar,"新建空白世界",()=>Use(Workshop.Create()),true);
        Add(bar,"继承区划和车站",()=>Use(Workshop.Create(Pick().Path,true,title:Pick().Title+" · 新编")));
        Add(bar,"完整复制",()=>Use(Workshop.Create(Pick().Path,title:Pick().Title+" · 副本")));
        Add(bar,"导入本地包",()=>{var dlg=new OpenFileDialog{Filter="运行图数据库|*.db"};if(dlg.ShowDialog(this)!=true)return; Store.Install(dlg.FileName,"imported"); RefreshLibrary(); Status.Text="已导入为独立包。";});
        Add(bar,"GitHub / 本地 GTFS",StartGtfs);
        var filters=new WrapPanel{Margin=new Thickness(0,8,0,0)};Put(root,filters);
        var group=new ComboBox{Width=145,ItemsSource=new[]{"全部运行图与草稿","正式运行图","工作草稿","备份与恢复"},SelectedIndex=0,Margin=new Thickness(0,3,8,3)};
        var query=new TextBox{Width=195,VerticalContentAlignment=VerticalAlignment.Center,ToolTip="按标题、作者或版本筛选",Margin=new Thickness(0,3,8,3)};
        filters.Children.Add(group);filters.Children.Add(query);
        var info=Hint("选择一份运行图查看详细信息。双击打开草稿或创建可编辑副本。");
        void Load(){
            var q=query.Text.Trim();var mode=group.SelectedIndex;
            var items=sections.Where(x=>mode switch{1=>x.Dir.StartsWith("data"),2=>x.Name==Draft,3=>x.Dir.StartsWith("backups"),_=>!x.Dir.StartsWith("backups")})
                .SelectMany(x=>Directory.GetFiles(Store.Folder(x.Dir),"*.db",new EnumerationOptions{RecurseSubdirectories=x.Dir.StartsWith("data/"),AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true}).Select(f=>Inspect(f,x.Name)))
                .Where(i=>(i.Title+i.Author+i.Version).Contains(q,StringComparison.OrdinalIgnoreCase)).OrderByDescending(i=>i.Updated).ToList();
            grid.ItemsSource=items;Status.Text=$"共 {items.Count} 项　·　草稿只在编辑器显示。备份可在“备份与恢复”中打开为新草稿。";
        }
        group.SelectionChanged+=(_,_)=>Do(Load); query.KeyDown+=(_,e)=>{if(e.Key==Key.Enter)Do(Load);}; Add(filters,"搜索 / 刷新",Load);
        Add(filters,"备份与恢复",()=>group.SelectedIndex=3);
        var bottom=new WrapPanel();Put(root,bottom,Dock.Bottom);Put(root,info,Dock.Bottom);
        Add(bottom,"打开 / 恢复为草稿",OpenItem,true);
        Add(bottom,"备份",()=>{using var db=Store.Open(Pick().Path);Store.Snapshot(db,Path.Combine(Store.Folder("backups/manual"),$"manual_{Guid.NewGuid():N}.db"));Status.Text="已建立手动备份。";});
        Add(bottom,"打开所在位置",()=>Process.Start("explorer.exe","/select,\""+Pick().Path+"\""));
        Add(bottom,"删除",()=>{
            var it=Pick();if(it.Source=="内置"||it.Path==work?.FileName||it.Path==work?.Target)throw new InvalidOperationException("不能删除内置或正在编辑的项目。请先切换草稿。");
            bool backup=it.Source.EndsWith("备份");
            if(!Confirm($"删除「{it.Title}」？\n{it.Path}\n"+(backup?"此备份将永久删除。":"将先建立自动备份。")))return;
            using var guard=it.Source==Draft?Workshop.Resume(it.Path):null;
            if(!backup){using var db=Store.Open(it.Path);Store.Snapshot(db,Path.Combine(Store.Folder("backups/auto"),$"deleted_{Guid.NewGuid():N}.db"));}
            guard?.Dispose();File.Delete(it.Path);Load();
        });
        foreach(var (label,field,width) in new[]{("运行图","Title",255),("来源","Source",98),("车次","Trips",65),("车站","Stations",65),("作者","Author",90),("版本","Version",75),("适用日期","Date",105),("修改时间","Updated",143)})
            grid.Columns.Add(new DataGridTextColumn{Header=label,Binding=new Binding(field){StringFormat=field=="Updated"?"yyyy-MM-dd HH:mm":null},Width=new DataGridLength(width,DataGridLengthUnitType.Star),MinWidth=width*0.8});
        grid.SelectionChanged+=(_,_)=>info.Text=grid.SelectedItem is Item i?$"{i.Note}\n{Path.GetRelativePath(Store.Root,i.Path)}":"";
        grid.MouseDoubleClick+=(_,e)=>{if(e.OriginalSource is DependencyObject el && ItemsControl.ContainerFromElement(grid,el) is DataGridRow)Do(OpenItem);};
        root.Children.Add(grid);Load();return root;
    }
    UIElement Overview(){
        var db=Current.Db;var stack=new StackPanel();
        stack.Children.Add(Hint($"{Store.Value(db,"select count(*) from admin_province")} 个省级单位    /    {Store.Value(db,"select count(*) from admin_city")} 个城市或地区    /    {Store.Value(db,"select count(*) from station")} 座车站    /    {Store.Value(db,"select count(*) from trip")} 趟车"));
        using var cmd=db.CreateCommand();cmd.CommandText="select title,author,version,date,description from meta";using var r=cmd.ExecuteReader();r.Read();
        foreach(var label in new[]{"标题","作者","版本","适用日期","简介"}.Select((text,i)=>(text,i))){
            var line=new DockPanel{Margin=new Thickness(0,5,0,5)};var key=Hint(label.text);key.Width=85;Put(line,key,Dock.Left);
            var value=new TextBlock{Text=r[label.i].ToString(),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,5)};line.Children.Add(value);stack.Children.Add(line);
        }
        var buttons=new WrapPanel();stack.Children.Add(buttons);
        Add(buttons,"修改资料 / 重命名",EditInfo,true);Add(buttons,"另存为新草稿",()=>UseCopy());
        Add(buttons,"手动备份",()=>Save(this,new()));Add(buttons,"导出分享包",()=>{
            var dlg=new SaveFileDialog{Filter="运行图数据库|*.db",FileName="Railway-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")};if(dlg.ShowDialog(this)==true){Store.Snapshot(db,dlg.FileName,true);Status.Text="分享包已导出："+dlg.FileName;}
        });
        stack.Children.Add(Hint("建议顺序：添加行政区划 → 建立车站 → 编排车次。也可以直接从 CSV 导入。\n草稿会保留在本机，只有发布后的运行图才会出现在 RailwayDesk。\n\n当前草稿："+Current.FileName+(work?.Target==null?"":"\n可更新的创作包："+Current.Target)));
        return new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    }
    void UseCopy(){var copy=Workshop.Create(Current.FileName,title:Current.Title+" · 副本");Use(copy);Body.Content=Overview();}
    void EditInfo(){
        var db=Current.Db;var panel=new StackPanel{Margin=new Thickness(18)};var win=new Window{Owner=this,Title="编辑运行图信息",Width=500,SizeToContent=SizeToContent.Height,Content=panel,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        List<TextBox> entries=[];
        using(var cmd=db.CreateCommand()) {cmd.CommandText="select title,author,version,date,description from meta";using var r=cmd.ExecuteReader();r.Read();
            foreach(var title in new[]{"标题（必填）","作者","版本","适用日期","简介"}){panel.Children.Add(Hint(title));var box=new TextBox{Text=r[entries.Count].ToString(),Padding=new Thickness(5),AcceptsReturn=entries.Count==4,Height=entries.Count==4?85:32,TextWrapping=TextWrapping.Wrap};entries.Add(box);panel.Children.Add(box);}}
        Add(panel,"保存资料",()=>{if(string.IsNullOrWhiteSpace(entries[0].Text))throw new Exception("请填写标题。");Current.BeforeChange();using var cmd=db.CreateCommand();cmd.CommandText="update meta set title=$p0,author=$p1,version=$p2,date=$p3,description=$p4";for(int i=0;i<entries.Count;i++)cmd.Parameters.AddWithValue("$p"+i,entries[i].Text.Trim());cmd.ExecuteNonQuery();win.DialogResult=true;},true);
        if(win.ShowDialog()==true){UpdateHeader();Body.Content=Overview();}
    }
    UIElement Csv(){var panel=new StackPanel();panel.Children.Add(Hint("选择包含 CSV 的文件夹，可导入完整运行图或分批添加资料。请先导出模板核对表头。\n使用 UTF-8 编码。时间使用 24 小时制，跨日需填写第几天，始发为第 1 天。"));var bar=new WrapPanel();panel.Children.Add(bar);
        Add(bar,"导入并预览",()=>{if(Exchange.Import(Current.Db,Current.BeforeChange)){UpdateHeader();Status.Text="已导入工作草稿，请检查后发布。";}},true);Add(bar,"导出数据 / 空白模板",()=>Exchange.Export(Current.Db));return panel;}
    void Save(object sender,RoutedEventArgs e)=>Do(()=>Status.Text="草稿已保存并创建手动备份："+Current.Backup(true));
    void Check(object sender,RoutedEventArgs e)=>Do(()=>{Store.RequireValid(Current.Db);MessageBox.Show(this,"完整性检查通过。\n"+Workshop.Warnings(Current.Db),"运行图检查");});
    void Preview(object sender,RoutedEventArgs e)=>Do(()=>{
        Store.RequireValid(Current.Db);var program=Path.Combine(Store.Root,"RailwayDesk.exe");if(!File.Exists(program))throw new FileNotFoundException("请将 RailwayDesk 与编辑器放在同一目录。");
        Process.Start(new ProcessStartInfo(program){ArgumentList={"--preview",Current.FileName}});
    });
    void Publish(object sender,RoutedEventArgs e)=>Do(()=>{
        Store.RequireValid(Current.Db);var warnings=Workshop.Warnings(Current.Db);bool replace=false;
        if(Current.Target!=null){var answer=MessageBox.Show(this,$"{warnings}\n\n是：备份后更新已关联的创作包\n{Current.Target}\n否：发布为另一个独立包","发布 · "+Current.Title,MessageBoxButton.YesNoCancel,MessageBoxImage.Question,MessageBoxResult.Cancel);if(answer==MessageBoxResult.Cancel)return;replace=answer==MessageBoxResult.Yes;}
        else if(!Confirm(warnings+"\n\n将「"+Current.Title+"」发布为新数据包？"))return;
        var path=Current.Publish(replace);Nav.SelectedIndex=0;RefreshLibrary();Status.Text="已发布，请在 RailwayDesk 数据包管理中启用："+path;
    });
    async void StartGtfs(){
        if(busy)return;busy=true;Shell.IsEnabled=false;string? tmp=null;
        try{
            Status.Text="从软件内置资料创建独立工作副本，不使用当前草稿。";
            var source=Path.Combine(Store.Root,"data","20261228.db");
            if(!File.Exists(source))throw new FileNotFoundException("GTFS 转换需要已核验的车站和区划基础包 data/20261228.db。源码版不附多源数据，可先新建世界并导入 CSV 示例。");
            using var candidate=Workshop.Create(source,true,title:"GTFS 导入");tmp=candidate.FileName;
            bool ok=await Exchange.Gtfs(candidate.Db);
            if(ok){var path=candidate.Publish(category:"downloaded");MessageBox.Show(this,"已添加独立数据包，不会自动切换或合并。\n"+path,"导入完成");}
        }catch(Exception ex){Error(ex);}finally{
            busy=false;Shell.IsEnabled=true;
            Do(()=>{if(tmp!=null)File.Delete(tmp);RefreshLibrary();});
        }
    }
}
