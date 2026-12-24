using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using RailwayShared;

namespace RailwayDesk;

internal record PackInfo(string FileName, string Source, string Title, string Author, string Version,
    string Date, string Description, long? Trains, long? Stations, string State);

internal sealed class Library(string root)
{
    public string Data { get; } = Path.Combine(root,"data");
    readonly string settings = Path.Combine(root,"desk.settings.json");
    static readonly (string Folder,string Source)[] categories = [
        ("", "软件内置"), ("builtin","软件内置"), ("custom","玩家创作"), ("imported","外部导入"), ("downloaded","GTFS")];

    public IEnumerable<(string FileName,string Source)> Files()
    {
        foreach(var (folder,source) in categories){
            var path=Path.Combine(Data,folder);
            if(!Directory.Exists(path)) continue;
            string[] files;
            try {
                files=Directory.GetFiles(path,"*.db",new EnumerationOptions{
                    RecurseSubdirectories=folder!="", IgnoreInaccessible=true, AttributesToSkip=FileAttributes.ReparsePoint});
            }catch(IOException){continue;}
            foreach(var file in files.Order(StringComparer.OrdinalIgnoreCase)) yield return (file,source);
        }
    }

    public string? Remembered(){
        if(!File.Exists(settings))return null;
        var relative=JsonSerializer.Deserialize<string>(File.ReadAllText(settings));
        if(string.IsNullOrWhiteSpace(relative))return null;
        // Only paths returned by Files() can be activated at startup.
        return Path.GetFullPath(relative,Data);
    }

    public void Remember(string file){
        var temporary=settings+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllText(temporary,JsonSerializer.Serialize(Path.GetRelativePath(Data,file)));
            File.Move(temporary,settings,true);
        }finally{if(File.Exists(temporary))File.Delete(temporary);}
    }

    public static SqliteConnection Open(string file){
        var db=new SqliteConnection(new SqliteConnectionStringBuilder{
            DataSource=file,Mode=SqliteOpenMode.ReadOnly,Pooling=false,DefaultTimeout=3}.ToString());
        try{
            db.Open();using var cmd=db.CreateCommand();cmd.CommandText="pragma trusted_schema=OFF; pragma query_only=ON";cmd.ExecuteNonQuery();
            return db;
        }catch{db.Dispose();throw;}
    }

    public static PackInfo Describe(string file,string source,string active){
        try{
            using var db=Open(file);using var cmd=db.CreateCommand();
            cmd.CommandText="select * from meta limit 1";
            Dictionary<string,string> meta=new(StringComparer.OrdinalIgnoreCase);
            using(var r=cmd.ExecuteReader()){
                if(!r.Read())throw new InvalidDataException("未找到数据包信息");
                for(int i=0;i<r.FieldCount;i++)meta[r.GetName(i)]=r.GetValue(i).ToString()??"";
            }
            string Field(string key)=>meta.TryGetValue(key,out var v)&&!string.IsNullOrWhiteSpace(v)?v:"—";
            cmd.CommandText="select (select count(*) from trip),(select count(*) from station)";
            using var counts=cmd.ExecuteReader();counts.Read();
            return new(file,source,Field("title"),Field("author"),Field("version"),Field("date"),Field("description"),
                counts.GetInt64(0),counts.GetInt64(1),file.Equals(active,StringComparison.OrdinalIgnoreCase)?"使用中":"");
        }catch(Exception ex){return new(file,source,Path.GetFileName(file),"—","—","—",ex.Message,null,null,"读取失败");}
    }
}

public partial class PackManager : Window
{
    readonly Library library;
    readonly string active;
    readonly Func<string,bool> activate;
    internal PackManager(Library library,string active,bool preview,Func<string,bool> activate){
        InitializeComponent();this.library=library;this.active=active;this.activate=activate;
        Hint.Text=preview?"临时预览 · 在此窗口切换数据包不会更改下次启动的选择。":"导入会创建独立副本，不覆盖原包。启用后，下次启动将继续使用该数据包。";
        Reload(active);
    }
    void Reload(string? preferred){
        var items=library.Files().Select(p=>Library.Describe(p.FileName,p.Source,active)).ToList();
        Packs.ItemsSource=items;
        Packs.SelectedItem=items.Find(p=>p.FileName.Equals(preferred,StringComparison.OrdinalIgnoreCase))??items.FirstOrDefault();
        if(Packs.SelectedItem!=null)Packs.ScrollIntoView(Packs.SelectedItem);
        UpdateDetails();
    }
    void Refresh(object s,RoutedEventArgs e)=>Reload((Packs.SelectedItem as PackInfo)?.FileName);
    void Inspect(object s,SelectionChangedEventArgs e)=>UpdateDetails();
    void UpdateDetails(){
        var item=Packs.SelectedItem as PackInfo;
        Use.IsEnabled=item?.Trains!=null;
        Details.Text=item==null?"暂无数据包。可导入本地 .db，或在编辑器中发布后刷新列表。":
            $"{item.Title}    ·    作者：{item.Author}    ·    版本：{item.Version}    ·    适用日期：{item.Date}\n{item.FileName}\n{item.Description}";
    }
    void ActivatePack(object s,RoutedEventArgs e){
        if(Packs.SelectedItem is PackInfo p && activate(p.FileName))DialogResult=true;
    }
    void Import(object s,RoutedEventArgs e){
        var dialog=new OpenFileDialog{Title="导入独立数据包",Filter="离线铁路时刻包|*.db"};
        if(dialog.ShowDialog(this)!=true)return;
        try{
            var file=Store.Install(dialog.FileName,"imported");
            Reload(file);Hint.Text="导入成功，未切换当前数据包。选择「启用此数据包」即可使用。";
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"导入失败",MessageBoxButton.OK,MessageBoxImage.Warning);}
    }
    void OpenFolder(object s,RoutedEventArgs e){
        try{
            var dir=Packs.SelectedItem is PackInfo p?Path.GetDirectoryName(p.FileName)!:library.Data;
            if(!Directory.Exists(dir))throw new DirectoryNotFoundException("数据目录不存在，请刷新列表。");
            Process.Start(new ProcessStartInfo(dir){UseShellExecute=true});
        }catch(Exception ex){MessageBox.Show(this,ex.Message,"无法打开文件夹");}
    }
}
