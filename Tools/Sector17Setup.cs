// Standalone current-user Windows installer. Payload and its SHA-256 are resources in this EXE.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Установка «Сектор 17»")]
[assembly: AssemblyProduct("Сектор 17")]
[assembly: AssemblyVersion("1.0.0.0")]

internal static class GameSetup
{
    internal const string Marker = ".sector17-installation";
    const string MarkerText = "Sector17 current-user game installation v1\n";
    static readonly HashSet<string> Top = new HashSet<string>(StringComparer.Ordinal)
    { "Sector17.exe","Sector17-DX12.exe","Sector17-DX12.cmd","Sector17-DX11.cmd","Sector17-RustEnvironment-DX12.cmd","Sector17-RustPlayer-DX12.cmd","UnityPlayer.dll","UnityCrashHandler64.exe","README.md","CREDITS.md","DiscordApplicationId.txt" };
    static readonly HashSet<string> Folders=new HashSet<string>(StringComparer.Ordinal){"Sector17_Data","D3D12","MonoBleedingEdge"};

    [STAThread] static int Main(string[] args)
    {
        bool verify=args.Length==2 && args[0]=="--verify-install";
        bool unattended=args.Length==1 && args[0]=="--install-current-user";Guid id;
        if(args.Length>0 && !unattended && (!verify || !Guid.TryParseExact(args[1],"N",out id)))return 2;
        try{
            string parent=verify?Path.Combine(Path.GetTempPath(),"Sector17-SetupTest-"+args[1]):
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sector17");
            string target=Path.GetFullPath(Path.Combine(parent,"Game"));
            if(verify||unattended){Install(target,delegate(int p,string m){});Console.WriteLine("Installed: "+target);return 0;}
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var form=new InstallWindow(target)){Application.Run(form);return form.Result;}
        }catch(Exception e){if(verify||unattended)Console.Error.WriteLine(e.Message);else MessageBox.Show(e.Message,"Установка «Сектор 17»",MessageBoxButtons.OK,MessageBoxIcon.Error);return 1;}
    }

    static void CheckAncestors(string name)
    {
        for(var d=new DirectoryInfo(name);d!=null;d=d.Parent)
            if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Папка установки не должна быть ссылкой: "+d.FullName);
    }
    static string SafeDestination(string stage,string name)
    {
        if(String.IsNullOrEmpty(name)||name.Length>240||name.Contains("\\")||Path.IsPathRooted(name))throw new InvalidDataException("Недопустимый путь в комплекте.");
        string[] parts=name.Split('/');
        if(parts.Length==1?!Top.Contains(parts[0]):!Folders.Contains(parts[0]))throw new InvalidDataException("Неизвестный раздел комплекта.");
        foreach(string part in parts){
            if(part.Length==0||part=="."||part==".."||part.TrimEnd(' ','.')!=part||part.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                throw new InvalidDataException("Недопустимое имя файла в комплекте.");
            string stem=part.Split('.')[0].ToUpperInvariant();
            if(stem=="CON"||stem=="NUL"||stem=="AUX"||stem=="PRN"||System.Text.RegularExpressions.Regex.IsMatch(stem,"^(COM|LPT)[1-9]$"))
                throw new InvalidDataException("Недопустимое имя устройства.");
        }
        string full=Path.GetFullPath(Path.Combine(stage,String.Join(Path.DirectorySeparatorChar.ToString(),parts)));
        if(!full.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Файл вне папки установки.");
        return full;
    }
    static Stream Resource(string name)
    {
        var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);if(stream==null)throw new InvalidDataException("Установщик неполон: скачайте его заново.");return stream;
    }
    static bool IsOwned(string target)
    {
        string f=Path.Combine(target,Marker);
        return File.Exists(f) && (File.GetAttributes(f)&FileAttributes.ReparsePoint)==0 && new FileInfo(f).Length<100 && File.ReadAllText(f)==MarkerText;
    }
    static void GameClosed(string target)
    {
        string path=Path.Combine(target,"Sector17.exe");
        foreach(var p in Process.GetProcessesByName("Sector17"))using(p){
            string active=null;try{active=p.MainModule.FileName;}catch(Win32Exception){}catch(InvalidOperationException){}
            if(String.Equals(path,active,StringComparison.OrdinalIgnoreCase))throw new IOException("Закройте игру из установленной папки и повторите установку.");
        }
    }
    // Deletes only files this invocation just created inside its unique staging directory.
    static void DiscardStage(string stage,List<string> created)
    {
        try{
            CheckAncestors(stage);
            var dirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(string f in created){CheckAncestors(Path.GetDirectoryName(f));if(File.Exists(f))File.Delete(f);
                for(string d=Path.GetDirectoryName(f);d!=null&&d.StartsWith(stage+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);d=Path.GetDirectoryName(d))dirs.Add(d);}
            var list=new List<string>(dirs);list.Sort(delegate(string a,string b){return b.Length.CompareTo(a.Length);});
            foreach(string d in list)if(Directory.Exists(d))Directory.Delete(d,false);
            if(Directory.Exists(stage))Directory.Delete(stage,false);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    internal static string Install(string target,Action<int,string> progress)
    {
        using(var mutex=new Mutex(false,@"Local\Sector17CurrentUserSetupV1")){
            bool locked;try{locked=mutex.WaitOne(0);}catch(AbandonedMutexException){locked=true;}
            if(!locked)throw new IOException("Другой установщик уже работает. Дождитесь его завершения.");
            try{return InstallExclusive(target,progress);}finally{mutex.ReleaseMutex();}
        }
    }
    static string InstallExclusive(string target,Action<int,string> progress)
    {
        string parent=Path.GetDirectoryName(target);CheckAncestors(target);
        if(File.Exists(target)||(Directory.Exists(target)&&!IsOwned(target)))throw new IOException("Папка Game уже существует, но создана не этим установщиком. Её содержимое не изменено.");
        if(Directory.Exists(target))GameClosed(target);
        Directory.CreateDirectory(parent);
        string stage=Path.Combine(parent,".Sector17-install-"+Guid.NewGuid().ToString("N"));
        if(File.Exists(stage)||Directory.Exists(stage))throw new IOException("Не удалось создать временную папку.");
        Directory.CreateDirectory(stage);var created=new List<string>();string backup=null;
        try{
            progress(2,"Проверка комплекта игры…");
            string expected;using(var r=new StreamReader(Resource("Sector17.Game.sha256")))expected=r.ReadToEnd().Trim();
            using(var z=Resource("Sector17.Game.zip")){
                string actual;using(var sha=SHA256.Create()){actual=BitConverter.ToString(sha.ComputeHash(z)).Replace("-","");}
                if(!String.Equals(expected,actual,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Файл повреждён. Скачайте установщик заново.");
                z.Position=0;using(var zip=new ZipArchive(z,ZipArchiveMode.Read,true)){
                    var files=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0,done=0;
                    if(zip.Entries.Count<10||zip.Entries.Count>20000)throw new InvalidDataException("Некорректный комплект.");
                    foreach(var e in zip.Entries){
                        if(!files.Add(SafeDestination(stage,e.FullName)))throw new InvalidDataException("Повторяющийся файл.");
                        total=checked(total+e.Length);if(total>8L*1024*1024*1024)throw new InvalidDataException("Некорректный объём комплекта.");
                    }
                    foreach(string item in new[]{"Sector17.exe","Sector17-DX12.exe","UnityPlayer.dll","Sector17_Data/globalgamemanagers","Sector17_Data/Managed/Assembly-CSharp.dll"})
                        if(zip.GetEntry(item)==null)throw new InvalidDataException("В комплекте не хватает файлов игры.");
                    foreach(var e in zip.Entries){
                        string f=SafeDestination(stage,e.FullName);Directory.CreateDirectory(Path.GetDirectoryName(f));CheckAncestors(Path.GetDirectoryName(f));
                        using(var dst=new FileStream(f,FileMode.CreateNew,FileAccess.Write,FileShare.None)){created.Add(f);using(var src=e.Open())src.CopyTo(dst);
                            if(dst.Length!=e.Length)throw new InvalidDataException("Файл игры не распакован полностью.");}
                        done+=e.Length;progress(8+(int)(88*done/Math.Max(1L,total)),"Установка файлов игры…");
                    }
                }
            }
            string marker=Path.Combine(stage,Marker);created.Add(marker);File.WriteAllText(marker,MarkerText,new UTF8Encoding(false));
            progress(97,"Завершение установки…");CheckAncestors(target);
            if(Directory.Exists(target)){
                if(!IsOwned(target))throw new IOException("Папка установки изменилась.");GameClosed(target);
                backup=Path.Combine(parent,"Game.previous-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8));
                Directory.Move(target,backup);
            }
            try{Directory.Move(stage,target);}catch{
                if(backup!=null&&Directory.Exists(backup)&&!Directory.Exists(target)&&!File.Exists(target))Directory.Move(backup,target);
                throw;
            }
            progress(100,"Игра установлена");return backup;
        }finally{if(Directory.Exists(stage))DiscardStage(stage,created);}
    }
}

internal sealed class InstallWindow:Form
{
    readonly string target;readonly Label message;readonly ProgressBar bar;readonly Button action,close;
    bool working,finished;internal int Result=0;
    internal InstallWindow(string path)
    {
        target=path;Text="Установка «Сектор 17»";ClientSize=new Size(590,260);StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=true;Font=new Font("Segoe UI",10);
        var heading=new Label{Text="Сектор 17",Font=new Font("Segoe UI",21,FontStyle.Bold),Location=new Point(20,15),Size=new Size(540,45)};
        message=new Label{Text="Игра будет установлена для текущего пользователя:\n"+target+"\n\nСохранения и ваши записи для радио не изменятся.",Location=new Point(23,69),Size=new Size(545,78),AutoEllipsis=true};
        bar=new ProgressBar{Location=new Point(24,156),Size=new Size(541,16),Minimum=0,Maximum=100};
        action=new Button{Text="Установить",Location=new Point(283,197),Size=new Size(159,39)};
        close=new Button{Text="Отмена",Location=new Point(449,197),Size=new Size(116,39)};
        Controls.AddRange(new Control[]{heading,message,bar,action,close});AcceptButton=action;CancelButton=close;
        close.Click+=delegate{Close();};FormClosing+=delegate(object o,FormClosingEventArgs e){if(working)e.Cancel=true;};
        action.Click+=delegate{
            if(finished){Process.Start(new ProcessStartInfo(target){UseShellExecute=true});return;}
            working=true;action.Enabled=close.Enabled=false;var job=new BackgroundWorker{WorkerReportsProgress=true};
            job.ProgressChanged+=delegate(object s,ProgressChangedEventArgs e){bar.Value=e.ProgressPercentage;message.Text=(string)e.UserState;};
            job.DoWork+=delegate(object s,DoWorkEventArgs e){e.Result=GameSetup.Install(target,delegate(int value,string text){job.ReportProgress(value,text);});};
            job.RunWorkerCompleted+=delegate(object s,RunWorkerCompletedEventArgs e){
                working=false;action.Enabled=close.Enabled=true;
                if(e.Error!=null){Result=1;message.Text="Установка не завершена.";MessageBox.Show(this,e.Error.Message,Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);return;}
                Result=0;finished=true;close.Text="Готово";action.Text="Открыть папку";message.Text="Готово. Для обычного запуска откройте Sector17.exe, для совместимого режима DirectX 11 — Sector17-DX11.cmd.\n"+target+
                    (e.Result!=null?"\nПредыдущая копия сохранена рядом в папке "+Path.GetFileName((string)e.Result):"");
            };job.RunWorkerAsync();
        };
    }
}
