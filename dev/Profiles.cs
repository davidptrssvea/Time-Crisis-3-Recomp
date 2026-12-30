using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed partial class Tc3 {
    static readonly string[] Seats={"Solo","Local P1","Local P2","LAN host","LAN join"};
    static string ProfilePath(string root,string board,int seat,bool controls){
        string dir=Path.Combine(root,"profiles",board);
        if(controls && seat<2)return Path.Combine(dir,"controls-P1.ini");
        return Path.Combine(dir,seat==0?"solo":seat<=2?"local":"lan",
            seat==0?"":seat%2==1?"P1":"P2",controls?"controls.ini":"settings.ini");
    }
    static string[] Entries(string path){
        if(!File.Exists(path))return new string[0];
        if(new FileInfo(path).Length>16384)throw new IOException("Profile too large.");
        return File.ReadAllLines(path).Where(x=>x.StartsWith("VPN3_") && x.Contains("=")).ToArray();
    }
    static void ResetGroup(string root,string board,int seat,bool controls){
        File.Delete(ProfilePath(root,board,seat,controls));
    }
    static void CheckProfiles(Window owner,string root){
        string board=Options[0].Value;
        var seats=Enumerable.Range(0,Seats.Length);
        if(seats.Select(i=>ProfilePath(root,board,i,false)).Distinct().Count()!=5 ||
           seats.Select(i=>ProfilePath(root,board,i,true)).Distinct().Count()!=4)
            throw new InvalidDataException("Profile paths overlap.");
        string one=ProfilePath(root,board,0,true),two=ProfilePath(root,board,2,true);
        string solo=ProfilePath(root,board,0,false);
        if(File.Exists(one) || File.Exists(two) || File.Exists(solo))throw new IOException("Use a fresh launcher test folder.");
        Directory.CreateDirectory(Path.GetDirectoryName(solo));
        Directory.CreateDirectory(Path.GetDirectoryName(two));
        string previous=PairValue("mode");
        try{
            PairOptions[0].Set("Kk");
            File.WriteAllLines(one,new[]{"VPN3_KEYS_SHOOT=71","VPN3_P1_SHOOT=9"});
            File.WriteAllText(two,"VPN3_KEYS_SHOOT=71");
            File.WriteAllLines(solo,new[]{"VPN3_VOLUME_MASTER=67","VPN3_SHARPNESS=48","VPN3_SENSITIVITY=113"});
            bool duplicate=false;
            try{CheckLocal(root);}catch(IOException){duplicate=true;}
            if(!duplicate)throw new InvalidDataException("Shared keyboard conflict.");
            Profiles(owner,root);
            ResetGroup(root,board,1,true);
            if(File.Exists(one) || !File.Exists(solo) || !File.Exists(two))throw new IOException("Failed to reset shared controls.");
            CheckLocal(root);
            ResetGroup(root,board,0,false);
            if(File.Exists(solo) || !File.Exists(two))throw new IOException("Failed to reset Solo.");
        }finally{
            PairOptions[0].Set(previous);
            File.Delete(solo);File.Delete(one);File.Delete(two);
        }
    }
    static void Profiles(Window owner,string testRoot=null){
        string board=Options[0].Value,root=testRoot??Root;
        var body=new StackPanel{Margin=new Thickness(25),Background=Color("081323")};
        var dialog=new Window{Title="Time Crisis 3   •   Profiles",Width=660,Height=520,
            Background=Color("081323"),WindowStartupLocation=WindowStartupLocation.CenterOwner,
            Content=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
        SveaTitleBar.Attach(dialog);
        body.Children.Add(Text(board+"    /    SAVED PROFILES",15,"5CE5FA",true));
        body.Children.Add(Text("Choose a player",26,"FFFFFF",true));
        body.Children.Add(Text("Changes saved in the pause menu take priority over launcher defaults. Reset a group to use the launcher values again on your next start.",15,"DCE3F3"));
        var chooser=new UniformGrid{Columns=5,Margin=new Thickness(0,12,0,14)};
        body.Children.Add(chooser);
        var tabs=Seats.Select(x=>new Button{Content=x,FontSize=15,Height=38,BorderThickness=new Thickness(0),Margin=new Thickness(0,0,4,0)}).ToArray();
        foreach(var tab in tabs)chooser.Children.Add(tab);
        var groups=new StackPanel();body.Children.Add(groups);
        Action<int> select=null;
        select=i=>{
            groups.Children.Clear();
            foreach(var tab in tabs){
                tab.Background=Color(tab==tabs[i]?"5CE5FA":"1B304B");
                tab.Foreground=Color(tab==tabs[i]?"081323":"FFFFFF");
            }
            foreach(bool controls in new[]{false,true}){
                string path=ProfilePath(root,board,i,controls);
                string title=controls?"Keys, mouse and gamepad":"Volume, display and aim";
                var row=new DockPanel{Margin=new Thickness(0,6,0,10)};
                var reset=new Button{Content="Reset",Width=95,Height=34,FontSize=15};
                DockPanel.SetDock(reset,Dock.Right);row.Children.Add(reset);
                var info=new StackPanel{Margin=new Thickness(0,0,12,0)};
                info.Children.Add(Text(title,17,"FFFFFF",true));
                string status;
                try{
                    var data=Entries(path);
                    reset.IsEnabled=File.Exists(path);
                    status=data.Length==0?"Launcher defaults":String.Join("   ·   ",data.Select(x=>{
                        string key=x.Split('=')[0];
                        if(controls)return key.StartsWith("VPN3_KEYS_")?"Keyboard":key.StartsWith("VPN3_BIND_")?"Mouse":"Gamepad";
                        var o=Options.FirstOrDefault(a=>a.Key==key);
                        string value=x.Substring(key.Length+1);
                        if(key=="VPN3_VOLUME_MASTER" && int.TryParse(value,out int legacy) && legacy>100 && legacy<=400)
                            value=Math.Min(100,(legacy*10+14)/29).ToString();
                        if(o==null)return key.Substring(5).Replace('_',' ')+" "+value;
                        int index=Array.IndexOf(o.Values,value);
                        string name=o.Caption.TrimEnd('%',' ');
                        return name+" "+(o.Caption.EndsWith("%")?value+"%":index>=0?o.Names[index]:value);
                    }).Distinct());
                }catch(Exception ex){status=ex.Message;reset.IsEnabled=File.Exists(path);}
                info.Children.Add(Text(status,14,"B9C9E2"));
                row.Children.Add(info);groups.Children.Add(row);
                string who=controls && i<2?"Solo and Local P1":Seats[i];
                reset.Click+=(s,e)=>{
                    if(MessageBox.Show(dialog,"Reset "+title.ToLowerInvariant()+" for "+board+" / "+who+"?",
                        "Use launcher defaults",MessageBoxButton.YesNo,MessageBoxImage.None,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                    try{ResetGroup(root,board,i,controls);select(i);}catch(Exception ex){MessageBox.Show(dialog,ex.Message);}
                };
            }
            groups.Children.Add(Text(i<2?"Solo and Local P1 share bindings. Each has its own volume, display and aim settings.":"This player has separate bindings and settings.",14,"F6CB61"));
        };
        foreach(var t in tabs)t.Click+=(s,e)=>select(Array.IndexOf(tabs,t));
        var done=new Button{Content="Done",Height=36,Width=110,FontSize=15,HorizontalAlignment=HorizontalAlignment.Right,IsCancel=true,IsDefault=true};
        done.Click+=(s,e)=>dialog.Close();body.Children.Add(done);
        select(0);
        if(testRoot==null){dialog.Owner=owner;dialog.ShowDialog();return;}
        foreach(int i in Enumerable.Range(0,5))select(i);
        select(0);
        var view=(ScrollViewer)dialog.Content;
        view.Measure(new Size(650,480));view.Arrange(new Rect(0,0,650,480));view.UpdateLayout();
        var bmp=new RenderTargetBitmap(650,480,96,96,PixelFormats.Pbgra32);
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen())dc.DrawRectangle(Color("081323"),null,new Rect(0,0,650,480));
        bmp.Render(visual);bmp.Render(view);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(root,"profiles.png")))enc.Save(f);
    }
}
