using Microsoft.Data.Sqlite;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace RailwayEditor;

internal static partial class Exchange
{
    static readonly Encoding Utf8 = new UTF8Encoding(true, true);
    static Window? Owner => Application.Current.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsEnabled);
    static bool Confirm(string text) => MessageBox.Show(text, "铁路运行图 · 数据交换", MessageBoxButton.OKCancel,
        MessageBoxImage.Question, MessageBoxResult.Cancel) == MessageBoxResult.OK;

    // No default selection is accepted until the user explicitly clicks Continue.
    static int Choose(string title, string explanation, IEnumerable<string> options, string action = "继续")
    {
        var dialog = new Window { Title = title, Width = 660, Height = 420, MinWidth = 460, MinHeight = 320,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, FontSize = 15, ShowInTaskbar = false };
        if (Owner is Window owner) { dialog.Owner = owner; dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
        var root = new DockPanel { Margin = new Thickness(18) };
        var intro = new TextBlock { Text = explanation, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,14) };
        DockPanel.SetDock(intro, Dock.Top); root.Children.Add(intro);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,14,0,0) };
        var ok = new Button { Content = action, Padding = new Thickness(20,6,20,6), IsDefault = true };
        var cancel = new Button { Content = "取消", IsCancel = true, Margin = new Thickness(8,0,0,0), Padding = ok.Padding };
        buttons.Children.Add(ok); buttons.Children.Add(cancel); DockPanel.SetDock(buttons, Dock.Bottom); root.Children.Add(buttons);
        var list = new ListBox { ItemsSource = options.ToList(), SelectedIndex = 0 };
        var style = new Style(typeof(ListBoxItem)); style.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(8)));
        list.ItemContainerStyle = style; root.Children.Add(list); dialog.Content = root;
        ok.Click += (_,_) => { if (list.SelectedIndex >= 0) dialog.DialogResult = true; };
        return dialog.ShowDialog() == true ? list.SelectedIndex : -1;
    }

    static SqliteConnection Copy(SqliteConnection db)
    {
        var tmp = new SqliteConnection("Data Source=:memory:");
        try { tmp.Open(); db.BackupDatabase(tmp); Run(tmp,"pragma foreign_keys=on"); return tmp; }
        catch { tmp.Dispose(); throw; }
    }
    static void Run(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = sql; cmd.ExecuteNonQuery();
    }
    static IEnumerable<string[]> Query(SqliteConnection db, string sql)
    {
        using var cmd = db.CreateCommand(); cmd.CommandText = sql; using var r = cmd.ExecuteReader();
        while (r.Read()) {
            var fields = new string[r.FieldCount];
            for(int i=0;i<fields.Length;i++) fields[i] = r.IsDBNull(i) ? "" : Convert.ToString(r.GetValue(i), CultureInfo.InvariantCulture)!;
            yield return fields;
        }
    }
    sealed class Writer : IDisposable
    {
        readonly SqliteCommand command;
        public Writer(SqliteConnection db, SqliteTransaction transaction, string sql, int fields)
        {
            command = db.CreateCommand(); command.Transaction = transaction; command.CommandText = sql;
            for (var i=0; i<fields; i++) command.Parameters.AddWithValue("$"+i, DBNull.Value);
        }
        public void Add(params object?[] args)
        {
            for(int i=0; i<args.Length; i++) command.Parameters[i].Value = args[i] ?? DBNull.Value;
            command.ExecuteNonQuery();
        }
        public void Dispose() => command.Dispose();
    }
    static readonly (string File, string Header, string Sql)[] Tables = [
        ("metadata.csv", "名称,作者,版本,简介,日期", "select title,author,version,description,date from meta"),
        ("regions.csv", "省份,城市", "select p.province,c.city from admin_province p left join admin_city c on p.province=c.province order by 1,2"),
        ("stations.csv", "电报码,站名,全拼,简拼,省份,城市", "select code,name,py,short,province,city from station order by code"),
        ("trains.csv", "运行编号,车次,类型", "select id,numbers,kind from trip order by id"),
        ("stops.csv", "运行编号,站序,当前车次,电报码,到达日,到达时间,发车日,发车时间", "select id,seq+1,number,code,arr,dep from stop order by id,seq")
    ];
    static string Escape(string v)
    {
        // Avoid evaluating untrusted text as spreadsheet formulas. Escape literal leading apostrophes reversibly.
        if (v.StartsWith('\'') || v.TrimStart() is [ '=' or '+' or '-' or '@', .. ]) v = "'" + v;
        return "\""+v.Replace("\"","\"\"")+"\"";
    }
    static string Unescape(string v) => v.StartsWith('\'') && (v.StartsWith("''") || v[1..].TrimStart() is [ '=' or '+' or '-' or '@', .. ]) ? v[1..] : v;
    static (string day, string time) SplitTime(string raw)
    {
        if (raw == "") return ("", "");
        var m=int.Parse(raw,CultureInfo.InvariantCulture); return ((m/1440+1).ToString(), $"{m/60%24:00}:{m%60:00}");
    }
    static void WriteCsv(SqliteConnection db, string folder, bool template)
    {
        foreach(var (file,header,sql) in Tables) {
            using var output = new StreamWriter(new FileStream(Path.Combine(folder,file), FileMode.CreateNew), Utf8);
            output.WriteLine(header);
            if(template) continue;
            foreach(var r in Query(db,sql)) {
                string[] row = r;
                if(file=="stops.csv") {
                    var a=SplitTime(r[4]); var d=SplitTime(r[5]); row=[r[0],r[1],r[2],r[3],a.day,a.time,d.day,d.time];
                }
                output.WriteLine(string.Join(",", row.Select(Escape)));
            }
        }
    }
    internal static void Export(SqliteConnection db)
    {
        var mode=Choose("导出 CSV", "生成独立文件夹。使用 UTF-8 BOM，日期从第 1 天起算，时刻为 HH:mm。用表格软件打开时，将编号和时刻列按文本导入，以保留前导零。",
            ["导出当前工作副本 · 全部五张表", "导出空白模板 · 仅含表头"]);
        if(mode<0) return;
        var dlg=new OpenFolderDialog { Title="选择导出位置（自动新建子文件夹）" }; if(dlg.ShowDialog()!=true) return;
        var folder=Path.Combine(dlg.FolderName,(mode==0?"运行图":"空白模板")+DateTime.Now.ToString("_yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(folder); WriteCsv(db,folder,mode==1);
        MessageBox.Show("已导出到：\n"+folder,"CSV 导出完成");
    }

    sealed record Record(string File,long Line,string[] Fields)
    {
        public InvalidDataException Error(string message) => new($"{File} 第 {Line} 行：{message}");
    }
    static IEnumerable<Record> Parse(Stream stream, string file, string columns, bool workshop=false)
    {
        using var parser = new TextFieldParser(stream, Utf8, true) { TrimWhiteSpace = false, HasFieldsEnclosedInQuotes = true };
        parser.SetDelimiters(",");
        string[] Read() {
            try { return parser.ReadFields() ?? []; }
            catch (MalformedLineException ex) { throw new InvalidDataException($"{file} 第 {ex.LineNumber} 行：CSV 引号或换行格式不正确"); }
        }
        var header=Read().Select(x=>x.Trim()).ToArray();
        if(header.Distinct().Count()!=header.Length) throw new InvalidDataException(file+" 第 1 行：表头重复");
        var indexes=columns.Split(',').Select(name=>{
            var i=Array.IndexOf(header,name.TrimEnd('?'));
            if(i<0 && !name.EndsWith('?')) throw new InvalidDataException($"{file} 第 1 行：缺少列 {name}");
            return i;
        }).ToArray();
        while(!parser.EndOfData) {
            var line=parser.LineNumber; var values=Read();
            if(values.Length!=header.Length) throw new InvalidDataException($"{file} 第 {line} 行：需要 {header.Length} 列，实际 {values.Length} 列");
            string Get(int i)=>i<0?"":workshop?Unescape(values[i]):values[i].Trim();
            yield return new(file,line,indexes.Select(Get).ToArray());
        }
    }
    static int? Time(string day,string clock)
    {
        if(day=="" && clock=="") return null;
        if(!int.TryParse(day,out var n) || n<1 || !TimeOnly.TryParseExact(clock,["H:mm","HH:mm","H:mm:ss","HH:mm:ss"], CultureInfo.InvariantCulture,DateTimeStyles.None,out var t) || t.Second!=0)
            throw new FormatException("运行日从 1 开始，时间为 HH:mm；无到达或发车时，日与时间均须留空");
        return checked((n-1)*1440+t.Hour*60+t.Minute);
    }
    static string ApplyCsv(SqliteConnection db, string folder, int mode)
    {
        int[] selected=mode switch { 0=>[0,1,2,3,4],1=>[1],2=>[2],3=>[3,4],_=>throw new ArgumentOutOfRangeException(nameof(mode)) };
        if(mode==0) Run(db,"delete from stop; delete from trip; delete from station; delete from admin_city; delete from admin_province; delete from meta;");
        using var tx=db.BeginTransaction();
        using var meta=new Writer(db,tx,"insert into meta(title,author,version,description,date) values($0,$1,$2,$3,$4)",5);
        using var prov=new Writer(db,tx,"insert or ignore into admin_province(province) values($0)",1);
        using var city=new Writer(db,tx,"insert into admin_city(province,city) values($0,$1)",2);
        using var station=new Writer(db,tx,"insert into station(code,name,py,short,province,city) values($0,$1,$2,$3,$4,$5)",6);
        using var trip=new Writer(db,tx,"insert into trip(id,numbers,kind) values($0,$1,$2)",3);
        using var stop=new Writer(db,tx,"insert into stop(id,seq,number,code,arr,dep) values($0,$1,$2,$3,$4,$5)",6);
        var summary=new StringBuilder(); var ids=new HashSet<string>();
        var regions=QueryRegions(db,tx);
        foreach(int i in selected) {
            var (file,header,_)=Tables[i]; using var input=File.OpenRead(Path.Combine(folder,file)); int count=0;
            string preview="";
            foreach(var r in Parse(input,file,i==3?header+"?":header,true)) {
                var f=r.Fields; count++;
                if(count==1) {
                    preview=string.Join(" · ",f.Where(x=>x.Length>0)).ReplaceLineEndings(" ");
                    if(preview.Length>55) preview=preview[..55]+"…";
                }
                try {
                    if(string.IsNullOrWhiteSpace(f[0])) throw new FormatException("首列不能为空");
                    switch(i){
                        case 0: if(count>1) throw new FormatException("只能有一条元信息"); meta.Add(f); break;
                        case 1: prov.Add(f[0]); if(f[1]!="") {city.Add(f); regions.Add((f[0],f[1]));} break;
                        case 2: if(!regions.Contains((f[4],f[5]))) throw new FormatException($"行政区划不存在：{f[4]}/{f[5]}"); station.Add(f); break;
                        case 3: if(string.IsNullOrWhiteSpace(f[1])) throw new FormatException("缺少车次"); trip.Add(f[0],f[1],f[2]==""?f[1][..1]:f[2]); ids.Add(f[0]); break;
                        case 4:
                            if(!ids.Contains(f[0])) throw new FormatException("运行编号不在本批导入的 trains.csv 中："+f[0]);
                            if(!int.TryParse(f[1],out var seq) || seq<1) throw new FormatException("站序须为正整数");
                            stop.Add(f[0],seq-1,f[2],f[3],Time(f[4],f[5]),Time(f[6],f[7])); break;
                    }
                } catch(Exception ex) {throw r.Error(ex.Message);}
            }
            if(i==0 && count==0) throw new InvalidDataException("metadata.csv 第 2 行：缺少元信息");
            summary.AppendLine($"{file}：{count:N0} 条");
            if(count!=0) summary.AppendLine("  首条："+preview);
        }
        tx.Commit(); return summary.ToString();
    }
    static HashSet<(string,string)> QueryRegions(SqliteConnection db,SqliteTransaction tx)
    {
        using var cmd=db.CreateCommand(); cmd.Transaction=tx; cmd.CommandText="select province,city from admin_city";
        using var r=cmd.ExecuteReader(); HashSet<(string,string)> result=[]; while(r.Read()) result.Add((r.GetString(0),r.GetString(1))); return result;
    }
    internal static bool Import(SqliteConnection db, Action beforeChange)
    {
        string[] modes=["完整运行图 · 替换工作副本的全部内容", "追加行政区划 · regions.csv", "追加车站 · stations.csv", "追加一批车次 · trains.csv + stops.csv"];
        int mode=Choose("导入 CSV", "请选择导入范围。追加模式不会覆盖已有编号，冲突会中止整批操作。请先导入行政区划，再导入车站，最后导入车次。",modes);
        if(mode<0) return false;
        var dlg=new OpenFolderDialog { Title="选择 CSV 文件所在文件夹" }; if(dlg.ShowDialog()!=true) return false;
        using var tmp=Copy(db); var summary=ApplyCsv(tmp,dlg.FolderName,mode);
        var errors=Store.Validate(tmp);
        var warning=errors.Count==0?"校验通过。":"仅可作为草稿，发布前须修正：\n"+string.Join("\n",errors.Take(5));
        if(!Confirm($"导入预览 · {modes[mode]}\n\n{summary}\n{warning}\n\n确认后先备份，再写入工作副本。")) return false;
        beforeChange(); tmp.BackupDatabase(db); return true;
    }
}
