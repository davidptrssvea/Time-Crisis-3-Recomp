using System;
using System.IO;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
class Updates {
    [STAThread] static int Main(string[] args){
        bool check=args.Length==1&&args[0]=="--check";
        bool verify=args.Length==2&&args[0]=="--verify";
        string home=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'),temp=null;
        bool hidden=Environment.GetEnvironmentVariable("VPN3_HIDDEN_PROBE")!=null;
        try{
            if(verify){
                var meta=TC3Channel.Parse(File.ReadAllText(Path.Combine(args[1],TC3Channel.Meta)));
                meta.Verify(Path.Combine(args[1],TC3Channel.Package));return 0;
            }
            if(hidden)return 5;
            Version installed=new Version(File.ReadAllText(Path.Combine(home,"version.txt")).Trim());
            string local=null;
            if(!check){
                var answer=MessageBox.Show("Installed version "+installed+".\r\n\r\nYes   ·   Check GitHub for updates\r\nNo    ·   Open a local signed release folder","Time Crisis 3",MessageBoxButtons.YesNoCancel);
                if(answer==DialogResult.Cancel)return 0;
                if(answer==DialogResult.No){
                    using(var d=new FolderBrowserDialog{Description="Choose the folder containing TC3-release.txt and Setup"}){
                        if(d.ShowDialog()!=DialogResult.OK)return 0;
                        local=d.SelectedPath;
                    }
                }
            }
            var rel=local==null?TC3Channel.Latest().GetAwaiter().GetResult():TC3Channel.Parse(File.ReadAllText(Path.Combine(local,TC3Channel.Meta)));
            if(check)return rel.Version>installed?10:0;
            if(rel.Version<installed||local==null&&rel.Version==installed){MessageBox.Show("Your installation is up to date.","Time Crisis 3");return 0;}
            if(MessageBox.Show("Open signed Setup "+rel.Version+" for this installation?\r\n"+home+"\r\nYour profiles, calibration and game data will be kept.","Time Crisis 3",MessageBoxButtons.OKCancel)!=DialogResult.OK)return 0;
            string file;
            if(local==null){
                temp=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sveakungen","TC3-Setup",Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(temp);file=rel.Download(temp).GetAwaiter().GetResult();
                string cached=Path.Combine(Path.GetDirectoryName(temp),TC3Channel.Package);
                if(File.Exists(cached))File.Replace(file,cached,null);else File.Move(file,cached);
                Directory.Delete(temp);temp=null;file=cached;
            }else file=Path.Combine(local,TC3Channel.Package);
            rel.Verify(file);
            var psi=new ProcessStartInfo(file,"--target \""+home+"\""){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(file)};
            using(var setup=Process.Start(psi)){}
            return 0;
        }catch(Exception e){if(!check&&!verify&&!hidden)MessageBox.Show(e.GetBaseException().Message,"Time Crisis 3");return 1;}
        finally{if(temp!=null&&Directory.Exists(temp))Directory.Delete(temp,true);}
    }
}
