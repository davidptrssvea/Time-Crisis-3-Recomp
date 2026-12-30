using System;
using System.IO;
using System.IO.Compression;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Reflection;
using System.Collections.Generic;

class TCSetup : Form {
    const string Play="Play Time Crisis 3.exe";
    // Keep the film filter in sync with the engine's progressive scanout.
    // Use the same allowlist for extraction and replacement, version last.
    static readonly string[] UpdateFiles={"TC3.exe","tc3link.dll",Play,"TC3 Updates.exe",
        "TC3 Readme.txt","Font-Awesome.txt","resources/shaders/dx11/interlace.fx","version.txt"};
    static readonly string Build=Assembly.GetExecutingAssembly().GetName().Version.ToString(3);
    TextBox source,bios,target;
    Label info;
    Button go;
    ProgressBar bar;
    bool working;
    static readonly Color Ink=Color.FromArgb(8,19,35), Cyan=Color.FromArgb(92,229,250);
    Label Caption(string text,int y,int size,Color color,int height=28){
        var l=new Label{Text=text,ForeColor=color,Font=new Font("Segoe UI",size,FontStyle.Bold),Location=new Point(28,y),Size=new Size(650,height)};
        Controls.Add(l);return l;
    }
    Button ActionButton(string text,int x,int y,int width){
        var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(width,34),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(27,57,85),ForeColor=Color.White};
        b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;
    }
    TextBox Field(string text,int y,bool file=false){
        Caption(text,y,10,Cyan);
        var box=new TextBox{Location=new Point(30,y+29),Width=525,BackColor=Color.FromArgb(240,246,252),BorderStyle=BorderStyle.FixedSingle};
        Controls.Add(box);
        ActionButton("Browse…",565,y+26,108).Click+=(o,e)=>{
            if(file){using(var d=new OpenFileDialog{Filter="System 246 BIOS|*.7d;*.zip;*.7z|All files|*.*"})if(d.ShowDialog()==DialogResult.OK)box.Text=d.FileName;}
            else using(var d=new FolderBrowserDialog{Description=text,SelectedPath=box.Text})if(d.ShowDialog()==DialogResult.OK)box.Text=d.SelectedPath;
        };return box;
    }
    TCSetup(string path){
        Text="Time Crisis 3   •   Setup";Font=new Font("Segoe UI",11);
        AutoScaleMode=AutoScaleMode.Dpi;AutoScroll=true;StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new Size(704,535);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;BackColor=Ink;
        Caption("SYSTEM 246     /     WINDOWS x64     /     "+Build,21,10,Cyan);
        Caption("Time Crisis 3",47,24,Color.White,53);
        source=Field("01     Game or MAME folder    ·    card(s) and DVD (CHD or ISO)",112);
        bios=Field("02     System 246 BIOS    ·    leave blank to detect sys246.zip",190,true);
        target=Field("03     Portable installation folder",268);
        info=Caption("",348,10,Color.White,62);
        bar=new ProgressBar{Location=new Point(30,415),Size=new Size(643,9)};Controls.Add(bar);
        go=ActionButton("Install",455,453,218);go.BackColor=Cyan;go.ForeColor=Ink;
        var check=ActionButton("Check files",235,453,200);
        target.TextChanged+=(o,e)=>{
            bool update=Existing(target.Text);source.Enabled=bios.Enabled=check.Enabled=!update;
            info.Text=update?"Existing installation found. Game data, profiles and calibration will be kept. Close the game and launcher before updating.":"Select your own files. Allow 8 GB of free space. Setup builds each recognized board locally and leaves your originals untouched.";
            go.Text=update?"Update / repair":"Install";
        };
        target.Text=path??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sveakungen","TC3-Recomp");
        FormClosing+=(o,e)=>e.Cancel=working;
        EventHandler start=async(o,e)=>{
            bool test=o==check;
            if(go.Text=="Finish"){Close();return;}
            string from=source.Text,fw=bios.Text,to=target.Text;
            working=true;foreach(Control c in Controls)if(c is Button||c is TextBox)c.Enabled=false;
            try{
                await Task.Run(()=>Install(from,fw,to,(v,s)=>Invoke(new Action(()=>{bar.Value=v;info.Text=s;})),test));
                if(test){foreach(Control c in Controls)c.Enabled=true;}
                else{go.Text="Finish";go.Enabled=true;}
            }catch(Exception x){
                foreach(Control c in Controls)c.Enabled=true;
                source.Enabled=bios.Enabled=check.Enabled=!Existing(to);
                info.Text=x.GetBaseException().Message;
            }
            finally{working=false;}
        };
        go.Click+=start;check.Click+=start;
    }
    static bool Existing(string dir)=>Directory.Exists(dir)&&File.Exists(Path.Combine(dir,Play))&&File.Exists(Path.Combine(dir,"TC3.exe"))&&
        new[]{"","TST1","TST3"}.Any(n=>File.Exists(Path.Combine(dir,n,"tc3-guest.dll")));
    static void CheckPath(string path){
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Choose a local folder without directory links.");
    }
    static void ReplaceHost(string src,string dest,string backup){
        var version=Path.Combine(dest,"version.txt");
        if(File.Exists(version)&&Version.TryParse(File.ReadAllText(version).Trim(),out var old)&&old>new Version(Build))
            throw new IOException("A newer version is installed.");
        Directory.CreateDirectory(backup);
        var done=new Stack<string>();
        try{
            foreach(var n in UpdateFiles){
                string a=Path.Combine(src,n),b=Path.Combine(dest,n),c=Path.Combine(backup,n);
                CheckPath(Path.GetDirectoryName(b));
                Directory.CreateDirectory(Path.GetDirectoryName(b));
                Directory.CreateDirectory(Path.GetDirectoryName(c));
                if(File.Exists(b)){
                    if((File.GetAttributes(b)&FileAttributes.ReparsePoint)!=0)throw new IOException("Linked file in installation.");
                    File.Replace(a,b,c);
                }else File.Move(a,b);
                done.Push(n);
            }
        }catch{
            while(done.Count!=0){
                string n=done.Pop(),b=Path.Combine(dest,n),c=Path.Combine(backup,n);
                if(File.Exists(c))File.Replace(c,b,null);else File.Delete(b);
            }
            throw;
        }
    }
    static void Install(string from,string bios,string dest,Action<int,string> report,bool test=false){
        if(test)dest=Path.Combine(Path.GetTempPath(),Path.GetRandomFileName());
        if(!Path.IsPathRooted(dest)||dest.StartsWith(@"\\")||dest.Length>108)throw new IOException("Choose a short local path.");
        dest=Path.GetFullPath(dest).TrimEnd('\\');
        var parent=Directory.GetParent(dest);
        if(parent==null||File.Exists(dest))throw new IOException("Choose a new folder.");
        CheckPath(dest);
        bool update=Existing(dest);
        if(!update&&Directory.Exists(dest)&&Directory.EnumerateFileSystemEntries(dest).Any())throw new IOException("Choose an empty folder or an existing TC3 installation.");
        if(!update&&(!Directory.Exists(from)||(!string.IsNullOrWhiteSpace(bios)&&!File.Exists(bios))))throw new IOException("Check the game folder and BIOS path.");
        if(new DriveInfo(Path.GetPathRoot(dest)).AvailableFreeSpace<(update?100000000L:8000000000L))throw new IOException("Insufficient disk space.");
        parent.Create();
        string stage=Path.Combine(parent.FullName,".tc3-"+Guid.NewGuid().ToString("N").Substring(0,12));
        string app=Path.Combine(stage,"app"),backup=Path.Combine(stage,"old");
        Directory.CreateDirectory(app);
        try{
            report(1,"Preparing installation");
            using(var zip=new ZipArchive(typeof(TCSetup).Assembly.GetManifestResourceStream("payload"),ZipArchiveMode.Read)){
                int j=0;
                foreach(var f in zip.Entries){
                    if(update&&!UpdateFiles.Contains(f.FullName))continue;
                    var path=Path.GetFullPath(Path.Combine(app,f.FullName));
                    if(!path.StartsWith(app+@"\",StringComparison.OrdinalIgnoreCase)||f.FullName.Contains(":"))throw new IOException("Invalid file path.");
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using(var s=f.Open())using(var w=File.Open(path,FileMode.CreateNew,FileAccess.Write))s.CopyTo(w);
                    if(++j%500==0)report(1+j*11/zip.Entries.Count,"Preparing local compiler");
                }
            }
            if(update){
                report(70,"Updating host files");
                ReplaceHost(app,dest,backup);
            }else{
                var psi=new ProcessStartInfo(Path.Combine(app,@"dev\python\python.exe"),"-E -s -B -X utf8 dev\\prepare.py \""+Path.Combine(Path.GetFullPath(from),".")+"\" \""+(string.IsNullOrWhiteSpace(bios)?"":Path.GetFullPath(bios))+"\""+(test?" --check":"")){
                    CreateNoWindow=true,UseShellExecute=false,WorkingDirectory=app,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
                string reason=null,summary=null;
                using(var p=Process.Start(psi)){
                    var errors=p.StandardError.ReadToEndAsync();
                    string line;
                    while((line=p.StandardOutput.ReadLine())!=null){
                        string[] a=line.Split(new[]{'|'},2);
                        if(a.Length==2&&a[0]=="ERROR")reason=a[1];
                        else if(a.Length==2&&int.TryParse(a[0],out int value)){
                            if(value==99)summary=a[1];
                            report(value,a[1]);
                        }
                    }
                    p.WaitForExit();
                    if(p.ExitCode!=0){
                        var log=Path.Combine(parent.FullName,Path.GetFileName(stage)+".log");
                        File.WriteAllText(log,errors.Result);
                        throw new IOException((reason??"Build failed.")+"  "+log);
                    }
                }
                if(test){
                    if(summary==null)throw new IOException("Incomplete verification.");
                    report(100,summary);return;
                }
                Directory.Delete(Path.Combine(app,"dev"),true);
                if(Directory.Exists(dest))Directory.Delete(dest,false);
                Directory.Move(app,dest);
            }
        }finally{
            if(Directory.Exists(stage)&&Directory.GetParent(stage).FullName==parent.FullName&&Path.GetFileName(stage).StartsWith(".tc3-"))Directory.Delete(stage,true);
        }
        report(100,"Ready. Open "+Play+" in "+dest);
    }
    [STAThread] static int Main(string[] a){
        if(a.Length==5&&(a[0]=="--silent"||a[0]=="--check")){
            try{Install(a[1],a[2],a[3],(v,s)=>File.AppendAllText(a[4],v+" "+s+Environment.NewLine),a[0]=="--check");return 0;}
            catch(Exception e){File.AppendAllText(a[4],e+Environment.NewLine);return 1;}
        }
        if(Environment.GetEnvironmentVariable("VPN3_HIDDEN_PROBE")!=null)return 5;
        Application.EnableVisualStyles();Application.Run(new TCSetup(a.Length==2&&a[0]=="--target"?a[1]:null));return 0;
    }
}
