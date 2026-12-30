using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls.Primitives;

sealed partial class Tc3 {
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string FileName=Path.Combine(Root,"tc3-settings.ini");
    static readonly string Engine=Path.Combine(Root,"TC3.exe");
    sealed class Option {
        public string Key, Caption;
        public string[] Values, Names;
        public ComboBox Combo;
        public Option(string key,string caption,string values,string names=null){
            Key=key;Caption=caption;Values=values.Split('|');Names=names==null?Values:names.Split('|');
            if(Values.Length!=Names.Length) throw new InvalidDataException(key);
        }
        public string Value=>Values[Combo.SelectedIndex];
        public void Set(string value){Combo.SelectedIndex=Math.Max(0,Array.IndexOf(Values,value));}
    }
    static string Range(int start,int end,int step,int first)=>string.Join("|",new[]{first}.Concat(
        Enumerable.Range(0,(end-start)/step+1).Select(i=>start+i*step).Where(i=>i!=first)));
    // A one-session choice. Direct Start always keeps the normal intro.
    static readonly Option Chapter=new Option("chapter","Start chapter","0|1|2|3|4|5|6|7|8|9|10",
        "Story with intro|Stage 1  /  Area 1|Stage 1  /  Area 2|Stage 1  /  Area 3|Stage 2  /  Area 1|Stage 2  /  Area 2|Stage 2  /  Area 3|Stage 3  /  Area 1|Stage 3  /  Area 2|Stage 3  /  Area 3|Final battle");
    static CheckBox SoloP2;
    static readonly Option Startup=new Option("startup","Startup","menu|solo|local","Launcher|Solo Play|Local co-op");
    static bool Direct(string[] args,string mode,bool shift){
        if(shift||args.Contains("--menu")||args.Contains("--settings")||mode=="menu")return false;
        return args.Contains("--direct")||mode=="direct"||Startup.Value!="menu";
    }
    static readonly Option[] Options={
        new Option("card","Arcade board","TST2|TST1|TST3","TST2   /   A9|TST1   /   A10|TST3   /   A9"),
        new Option("VPN3_RESOLUTION","Resolution","720p|original|1080p|4k|6x|uw1080|uw1440","720p|Original|1080p|4K|6× raster|2560×1080 Solo|3440×1440 Solo"),
        new Option("VPN3_WINDOW_MODE","Window mode","2|0|1","Windowed|Borderless|Fullscreen"),
        new Option("VPN3_ASPECT_RATIO","Aspect ratio","4:3|wide|16:9|ultra","4:3   Original|16:9   Wide|16:9   Stretch|21:9   Solo preview"),
        new Option("VPN3_VOLUME_MASTER","Volume  %",Range(0,100,5,70)),
        new Option("VPN3_VSYNC","VSync","0|1","Off|On"),
        new Option("TC4_LOW_LATENCY","Render queue","0|1","Standard|Low latency"),
        new Option("VPN3_SHOW_FPS","FPS counter","0|1","Off|On"),
        new Option("VPN3_CRT","CRT profile","off|arcade|soft|sharp|royale|sd|dx","Off|Arcade|Soft|Sharp|Royale|29-inch FST|46-inch projection"),
        new Option("VPN3_SHARPNESS","Sharpening  %",Range(0,100,5,0)),
        new Option("VPN3_AA","Anti-aliasing","off|fxaa","Off|FXAA"),
        new Option("VPN3_AF","Texture filtering","0|2|4|8|16","Default|2× AF|4× AF|8× AF|16× AF"),
        new Option("VPN3_HD_UI","HD HUD","1|0","On   /   5x|Off   /   Original"),
        new Option("TC4_LINK_INPUT","Controls","auto|m|1|K|r|d|s","Automatic|Mouse|Gamepad + gyro|Keyboard P1|Gun · Raw Input|Mouse · Raw Input|Sinden gun"),
        new Option("VPN3_SIGHT","Crosshair","standard|blue-circle|red-square|high-contrast|off|custom","Standard|Blue circle|Red square|High contrast|Off|Custom PNG"),
        new Option("VPN3_SIGHT_SIZE","Sight size  %",Range(50,250,10,100)),
        new Option("VPN3_SIGHT_THICKNESS","Thickness  %",Range(50,300,10,100)),
        new Option("VPN3_SINDEN_BORDER","Sinden border","0|50|100|150","Off|Thin|Standard|Thick"),
        new Option("VPN3_SENSITIVITY","Sensitivity  %",Range(10,300,10,100)),
        new Option("VPN3_MOUSE_AIM_OFFSET_X","Aim offset X",Range(-64,64,1,0)),
        new Option("VPN3_MOUSE_AIM_OFFSET_Y","Aim offset Y",Range(-64,64,1,0))
    };
    static readonly Dictionary<int,string> Keys = Map();
    static Dictionary<int,string> Map(){
        var keys=new Dictionary<int,string>{{-1,"Left mouse"},{-2,"Right mouse"},{-3,"Middle mouse"},{-4,"Mouse 4"},{-5,"Mouse 5"},
            {32,"Space"},{257,"Enter"},{258,"Tab"},{259,"Backspace"},{260,"Insert"},{261,"Delete"},{262,"Right arrow"},{263,"Left arrow"},
            {264,"Down arrow"},{265,"Up arrow"},{266,"Page up"},{267,"Page down"},{268,"Home"},{269,"End"},
            {340,"Left Shift"},{341,"Left Ctrl"},{342,"Left Alt"},{344,"Right Shift"},{345,"Right Ctrl"},{346,"Right Alt"}};
        for(int i=1;i<=12;i++)keys.Add(289+i,"F"+i);
        foreach(var c in "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ")keys.Add(c,c.ToString());
        return keys;
    }
    static Option Bind(bool keyboard,string name,string caption,int first){
        var ids=new[]{first}.Concat(Keys.Keys.Where(x=>x!=first&&(!keyboard||x>0))).ToArray();
        var o=new Option((keyboard?"VPN3_KEYS_":"VPN3_BIND_")+name,caption,string.Join("|",ids),string.Join("|",ids.Select(i=>i==0?"Unassigned":Keys[i])));
        o.Combo=new ComboBox{ItemsSource=o.Names,SelectedIndex=0,Height=30,FontSize=14,MaxDropDownHeight=280,Padding=new Thickness(6,4,0,0)};
        System.Windows.Automation.AutomationProperties.SetName(o.Combo,o.Caption);
        return o;
    }
    static Option P2(string key,string label,int id){var o=Bind(true,key,label,id);o.Key="P2_"+key;return o;}
    static readonly Option[][] Banks=new[]{
        new[]{Bind(false,"SHOOT","Shoot",-1),Bind(false,"RELOAD","Pedal",-2),Bind(false,"COIN","Credit",53),
            Bind(false,"START","Start",257),Bind(false,"FULLSCREEN","Fullscreen",300),Bind(false,"SCREENSHOT","Screenshot",301),Bind(false,"NEXT_WEAPON","Next weapon",0)},
        new[]{Bind(true,"SHOOT","Shoot",341),Bind(true,"RELOAD","Pedal",340),Bind(true,"COIN","Credit",53),
            Bind(true,"START","Start",257),Bind(true,"FULLSCREEN","Fullscreen",300),Bind(true,"SCREENSHOT","Screenshot",301),
            Bind(true,"NEXT_WEAPON","Next weapon",0),Bind(true,"AIM_LEFT","Aim left",65),Bind(true,"AIM_UP","Aim up",87),Bind(true,"AIM_DOWN","Aim down",83),Bind(true,"AIM_RIGHT","Aim right",68)},
        new[]{P2("SHOOT","Shoot",345),P2("RELOAD","Pedal",344),P2("COIN","Credit",54),P2("START","Start",50),
            P2("FULLSCREEN","Fullscreen",300),P2("SCREENSHOT","Screenshot",301),
            P2("NEXT_WEAPON","Next weapon",0),P2("AIM_LEFT","Aim left",263),P2("AIM_UP","Aim up",265),P2("AIM_DOWN","Aim down",264),P2("AIM_RIGHT","Aim right",262)}
    };
    static IEnumerable<Option> All=>Options.Concat(Banks.SelectMany(bank=>bank)).Concat(new[]{Startup}).Concat(PairOptions);
    static bool Unique()=>Banks.All(bank=>bank.Select(o=>o.Value).Distinct().Count()==bank.Length);
    static string[] SightFiles={"",""};
    static bool HideSights;
    static bool GoodPng(string file){
        if(!File.Exists(file))return false;
        try{
            using(var f=File.OpenRead(file)){
                var bmp=new PngBitmapDecoder(f,BitmapCreateOptions.DelayCreation,BitmapCacheOption.None).Frames[0];
                if(bmp.PixelWidth<1||bmp.PixelWidth>512||bmp.PixelHeight<1||bmp.PixelHeight>512)return false;
                var pixels=new byte[512*512*8];
                bmp.CopyPixels(pixels,512*8,0);
                return true;
            }
        }catch{return false;}
    }
    static void Mappings(Window owner){
        var dialog=new Window{Owner=owner,Title="Time Crisis 3   •   Bindings",Background=Color("081323"),Width=Math.Min(1040,SystemParameters.WorkArea.Width),Height=Math.Min(630,SystemParameters.WorkArea.Height),MinWidth=420,MinHeight=320,
            WindowStartupLocation=WindowStartupLocation.CenterOwner};
        SveaTitleBar.Attach(dialog);
        var pane=new StackPanel{Width=990};
        dialog.Content=new Viewbox{Child=pane};
        var columns=new UniformGrid{Columns=3};pane.Children.Add(columns);
        var original=All.ToDictionary(o=>o,o=>o.Value);
        var originalPaths=(string[])SightFiles.Clone();
        bool originalHide=HideSights;
        int b=0;
        foreach(var bank in Banks){
            var stack=new StackPanel{Margin=new Thickness(14)};
            columns.Children.Add(stack);
            stack.Children.Add(Text(new[]{"MOUSE  /  DESKTOP","KEYBOARD P1","KEYBOARD P2"}[b++],16,"5CE5FA",true));
            foreach(var o in bank){
                var row=new DockPanel{Margin=new Thickness(0,4,0,4)};
                var caption=Text(o.Caption,15,"F4F7FF");caption.Width=135;
                row.Children.Add(caption);row.Children.Add(o.Combo);stack.Children.Add(row);
            }
            if(b==1){
                stack.Children.Add(Text("CUSTOM SIGHTS",14,"5CE5FA",true));
                for(int seat=0;seat<2;seat++){
                    int i=seat;
                    var opt=i==0?Options[14]:PairOptions.First(o=>o.Key=="pair.sight2");
                    var line=new DockPanel{Margin=new Thickness(0,3,0,3)};
                    var clear=new Button{Content="Clear",Width=55};
                    DockPanel.SetDock(clear,Dock.Right);line.Children.Add(clear);
                    var browse=new Button{Height=30};
                    Action update=()=>{browse.Content="P"+(i+1)+"   /   "+(SightFiles[i]==""?"Choose PNG…":Path.GetFileName(SightFiles[i]));browse.ToolTip=SightFiles[i];};
                    update();
                    browse.Click+=(s,e)=>{
                        var dlg=new Microsoft.Win32.OpenFileDialog{Filter="PNG image|*.png"};
                        if(dlg.ShowDialog(dialog)!=true)return;
                        if(!GoodPng(dlg.FileName)){MessageBox.Show(dialog,"Choose a PNG up to 512 × 512 pixels.");return;}
                        SightFiles[i]=dlg.FileName;opt.Set("custom");update();
                    };
                    clear.Click+=(s,e)=>{SightFiles[i]="";if(opt.Value=="custom")opt.Set("");update();};
                    line.Children.Add(browse);stack.Children.Add(line);
                }
                var hide=new CheckBox{Content="Hide both crosshairs",IsChecked=HideSights,Foreground=Color("FFFFFF"),FontSize=14,Margin=new Thickness(0,7,0,0)};
                hide.Click+=(s,e)=>HideSights=hide.IsChecked==true;
                stack.Children.Add(hide);
            }
        }
        var note=Text("Choose one key per action in each column. Use separate keys for the two players. Space and 1 also work in mouse mode.",14,"F6CB61");
        pane.Children.Add(note);
        var accept=new Button{Content="Apply bindings",IsDefault=true,Height=40,FontSize=16,Margin=new Thickness(0,8,0,4)};
        pane.Children.Add(accept);
        accept.Click+=(s,e)=>{if(Unique())dialog.DialogResult=true;else note.Text="Assign a different key to each action in the same column.";};
        dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!Chapter.Combo.IsDropDownOpen&&!All.Any(o=>o.Combo.IsDropDownOpen))dialog.DialogResult=false;};
        if(dialog.ShowDialog()!=true){SightFiles=originalPaths;HideSights=originalHide;foreach(var pair in original)pair.Key.Set(pair.Value);}
        foreach(var bank in Banks)foreach(var o in bank)((Panel)o.Combo.Parent).Children.Remove(o.Combo);
    }
    static Brush Color(string hex)=> (Brush)new BrushConverter().ConvertFromString("#"+hex);
    static TextBlock Text(string text,int size,string color,bool bold=false){
        return new TextBlock{Text=text,Foreground=Color(color),FontSize=size,FontWeight=bold?FontWeights.Bold:FontWeights.Normal,
            TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,6)};
    }
    static void Load(string path){
        Bezel="";SightFiles=new[]{"",""};HideSights=false;SoloP2.IsChecked=false;foreach(var o in All)o.Set("");DefaultsForBoards();UpdateHint();
        if(!File.Exists(path))return;
        foreach(string line in File.ReadAllLines(path)){
            ReadRule(line);
            if(line.StartsWith("sight.png1="))SightFiles[0]=line.Substring(11);
            if(line.StartsWith("sight.png2="))SightFiles[1]=line.Substring(11);
            if(line.StartsWith("sight.hide="))HideSights=line=="sight.hide=1";
            if(line.StartsWith("solo_side=")){SoloP2.IsChecked=line=="solo_side=2";continue;}
            if(line.StartsWith("pair.bezel=")){Bezel=line.Substring(11);continue;}
            int at=line.IndexOf('=');
            if(at>0)All.FirstOrDefault(o=>o.Key==line.Substring(0,at))?.Set(line.Substring(at+1));
        }
        UpdateHint();
        foreach(var bank in Banks)
            if(bank.Select(o=>o.Value).Distinct().Count()!=bank.Length)foreach(var o in bank)o.Set("");
    }
    static void Save(string path){
        if(!Unique())throw new InvalidDataException("Check for duplicate keys under Bindings.");
        var tmp=path+"."+Guid.NewGuid().ToString("N");
        try{
            File.WriteAllLines(tmp,All.Select(o=>o.Key+"="+o.Value).Concat(Rules.Select(x=>"arcade."+x.Key+"="+x.Value)).Concat(Languages.Select(x=>"language."+x.Key+"="+x.Value)).Concat(new[]{"sight.png1="+SightFiles[0],"sight.png2="+SightFiles[1],"sight.hide="+(HideSights?"1":"0"),"pair.bezel="+Bezel,"solo_side="+(SoloP2.IsChecked==true?"2":"1")}));
            if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static ProcessStartInfo Command(){
        var run=new ProcessStartInfo(Engine,Options[0].Value){UseShellExecute=false,WorkingDirectory=Root};
        foreach(var key in new[]{"TC4_OPERATOR_TEST","TC3_PEER_KEYS","TC3_LINK","TC4_GUN_AXES","TC4_BEZEL","TC4_FULL_RASTER","TC4_LOCAL_BINDINGS","TC4_LINK_ID","TC4_LINK_LOCAL","TC4_LINK_SIDE","TC4_SPLIT_SCREEN","VPN3_RAW_MOUSE","TC3_WATCH","TC4_SUPER_SYSTEM256"})
            run.EnvironmentVariables.Remove(key);
        foreach(var o in All.Where(o=>o.Key.StartsWith("VPN3_")||o.Key=="TC4_LINK_INPUT"||o.Key=="TC4_LOW_LATENCY")){
            if(o.Value=="auto")run.EnvironmentVariables.Remove(o.Key);
            else run.EnvironmentVariables[o.Key]=o.Value;
        }
        bool ultra=Options[3].Value=="ultra";
        bool wide=ultra||Options[3].Value=="wide";
        run.EnvironmentVariables["TC3_WIDE"]=ultra?"2":wide?"1":"0";
        if(wide)run.EnvironmentVariables["VPN3_ASPECT_RATIO"]="4:3";
        var env=run.EnvironmentVariables;
        env.Remove("TC4_HIDE_AIM");if(HideSights)env["TC4_HIDE_AIM"]="1";
        for(int i=0;i<2;i++){
            string key=i==0?"VPN3_CUSTOM_CROSSHAIR":"VPN3_P2_CUSTOM_CROSSHAIR";
            env.Remove(key);
            if(GoodPng(SightFiles[i]))env[key]=SightFiles[i];
        }
        env["TC3_SOLO_P2"]=SoloP2.IsChecked==true?"1":"0";
        env["TC3_CHAPTER"]=Chapter.Value;env["TC3_ARCADE"]=Rule;env["TC3_LANGUAGE"]=Language;
        env["VPN3_CABINET_OUTPUTS"]=PairValue("outputs");
        env["TC3_GUN_DIR"]=Path.Combine(Root,"profiles",Options[0].Value,"guns");
        env["TC3_TEST_AXES2"]=PairValue("axis2");
        env["TC4_GUN_AXES"]=PairValue("axis1");
        env["VPN3_P2_SIGHT"]=PairValue("sight2");
        env["VPN3_P2_SIGHT_SIZE"]=PairValue("size2");env["VPN3_P2_SIGHT_THICKNESS"]=PairValue("thick2");
        env["TC3_SENS2"]=PairValue("sensitivity2");
        env["TC3_DX2"]=PairValue("x2");env["TC3_DY2"]=PairValue("y2");
        foreach(var o in Banks[2])env["TC3_"+o.Key]=o.Value;
        return run;
    }
    static Window Build(bool test){
        if(!test){
            var board=Options[0];
            var available=Enumerable.Range(0,board.Values.Length).Where(i=>InstalledBoard(board.Values[i])).ToArray();
            if(available.Length==0)throw new FileNotFoundException("No installed boards. Run Time Crisis 3 Setup.");
            board.Names=available.Select(i=>board.Names[i]).ToArray();
            board.Values=available.Select(i=>board.Values[i]).ToArray();
        }
        InitPair();
        var w=new Window{Title="Time Crisis 3   •   Solo & Link Play",MinWidth=480,MinHeight=320,
            WindowStartupLocation=WindowStartupLocation.CenterScreen,FontFamily=new FontFamily("Segoe UI")};
        SveaTitleBar.Attach(w);
        BuildHome(w,test);
        return w;
    }
    static bool InstalledBoard(string card){
        string dir=card=="TST2"?Root:Path.Combine(Root,card);
        return File.Exists(Path.Combine(dir,"tc3-guest.dll"))&&File.Exists(Path.Combine(dir,"TC3.elf"));
    }
    static int Launch(bool save){
        var run=Command();
        if(!File.Exists(Engine)||!InstalledBoard(Options[0].Value))throw new FileNotFoundException("Check the TC3 installation.");
        if(save)Save(FileName);
        using(var p=Process.Start(run)){
            if(save)foreach(Window w in Application.Current.Windows)w.Hide();
            p.WaitForExit();return p.ExitCode;
        }
    }
    [STAThread] static int Main(string[] args){
        bool test=args.Length==2&&args[0]=="--test";
        bool hidden=Environment.GetEnvironmentVariable("VPN3_HIDDEN_PROBE")!=null;
        try{
            var app=new Application();
            if(args.Contains("--no-artwork"))Environment.SetEnvironmentVariable("SVEA_HIDE_DEFAULTS","1");
            var win=Build(test);
            if(hidden && args.Length>0 && args[0]=="--link-test")return CheckLink(args);
            if(test){
                string root=Path.GetFullPath(args[1]);
                string path=Path.Combine(root,"fixture.ini");
                foreach(string board in Options[0].Values){
                    Options[0].Set(board);Options[1].Set("1080p");Save(path);Load(path);
                    var run=Command();
                    if(run.Arguments!=board||run.EnvironmentVariables["VPN3_RESOLUTION"]!="1080p"||
                       run.EnvironmentVariables["VPN3_VOLUME_MASTER"]!="70"||run.EnvironmentVariables.ContainsKey("TC4_LINK_ID"))return 3;
                }
                foreach(bool p2 in new[]{true,false}){
                    Banks[0][6].Set("81");Banks[2][6].Set("79");
                    HideSights=p2;SightFiles[0]="one.png";SightFiles[1]="two.png";
                    SoloP2.IsChecked=p2;Save(path);SoloP2.IsChecked=!p2;Load(path);
                    var solo=Command().EnvironmentVariables;
                    if(HideSights!=p2||SightFiles[0]!="one.png"||SightFiles[1]!="two.png"||
                       (solo["TC4_HIDE_AIM"]=="1")!=p2||solo["VPN3_BIND_NEXT_WEAPON"]!="81"||
                       Cabinet(true,1,null,true).EnvironmentVariables["VPN3_KEYS_NEXT_WEAPON"]!="79")return 22;
                    if(SoloP2.IsChecked!=p2 || solo["TC3_SOLO_P2"]!=(p2?"1":"0") ||
                       solo["TC4_LINK_ID"]!=null || solo["TC4_LINK_SIDE"]!=null)return 19;
                    foreach(var proc in new[]{Cabinet(true,0,null,true),Cabinet(true,1,null,true),
                                              Cabinet(false,0,null,true),Cabinet(false,1,null,true),ServiceCommand(path)})
                        if(proc.EnvironmentVariables["TC3_SOLO_P2"]!=null)return 20;
                }
                for(int seat=0;seat<3;seat++){
                    int width=seat==2?513:32;
                    var img=BitmapSource.Create(width,32,96,96,PixelFormats.Bgra32,null,
                        Enumerable.Repeat((byte)255,width*32*4).ToArray(),4*width);
                    var encoder=new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(img));
                    var file=Path.Combine(root,"test"+seat+".png");
                    using(var output=File.Create(file))encoder.Save(output);
                    if(GoodPng(file)!=(seat<2))return 26;
                    if(seat<2)SightFiles[seat]=file;
                }
                if(GoodPng(path)||Command().EnvironmentVariables["VPN3_CUSTOM_CROSSHAIR"]!=SightFiles[0]||
                    Cabinet(true,1,null,true).EnvironmentVariables["VPN3_CUSTOM_CROSSHAIR"]!=SightFiles[1])return 27;
                SoloP2.IsChecked=true;File.WriteAllText(path,"solo_side=3");Load(path);
                if(SoloP2.IsChecked!=false)return 21;
                foreach(var ch in Chapter.Values){
                    Chapter.Set(ch);Save(path);
                    if(File.ReadAllLines(path).Any(l=>l.StartsWith("chapter=")))return 17;
                    foreach(var proc in new[]{Command(),Cabinet(true,0,null,true),Cabinet(true,1,null,true),Cabinet(false,0,null,true)})
                        if(proc.EnvironmentVariables["TC3_CHAPTER"]!=ch)return 18;
                }
                Chapter.Set("0");
                var queue=Options.Single(o=>o.Key=="TC4_LOW_LATENCY");
                foreach(var value in queue.Values){
                    queue.Set(value);Save(path);queue.Set("");Load(path);
                    foreach(var proc in new[]{Command(),Cabinet(true,0,null,true),Cabinet(true,1,null,true),
                                              Cabinet(false,0,null,true),Cabinet(false,1,null,true)})
                        if(proc.EnvironmentVariables[queue.Key]!=value)return 16;
                }
                queue.Set("");
                foreach(var aspect in Options[3].Values)foreach(var hd in Options[12].Values){
                    Options[3].Set(aspect);Options[12].Set(hd);Save(path);
                    Options[3].Set("");Options[12].Set("");Load(path);
                    var single=Command();
                    foreach(var proc in new[]{single,Cabinet(true,0,null,true),Cabinet(true,1,null,true),Cabinet(false,1,null,true)}){
                        var e=proc.EnvironmentVariables;
                        if(e["TC3_WIDE"]!=(aspect=="ultra"?(proc==single?"2":"1"):aspect=="wide"?"1":"0") || e["VPN3_HD_UI"]!=hd ||
                           e["VPN3_ASPECT_RATIO"]!=(aspect=="16:9"?"16:9":"4:3"))return 15;
                    }
                }
                Options[3].Set("");Options[12].Set("");
                foreach(var res in new[]{"uw1080","uw1440"}){
                    Options[1].Set(res);
                    if(Command().EnvironmentVariables["VPN3_RESOLUTION"]!=res||
                       Cabinet(true,1,null,true).EnvironmentVariables["VPN3_RESOLUTION"]!="1080p")return 24;
                }
                Options[1].Set("");
                if(!CabinetPair.TestArrange())return 25;
                var none=Array.Empty<string>();
                if(Direct(none,null,false)||!Direct(none,"direct",false))return 8;
                Startup.Set("solo");Save(path);Startup.Set("");Load(path);
                if(Direct(new[]{"--menu"},null,false)||!Direct(none,null,false)||Direct(none,"menu",false)||Direct(none,"direct",true)||
                   Direct(new[]{"--settings"},null,false)||Command().EnvironmentVariables.ContainsKey("startup"))return 9;
                Banks[1][0].Set("74");Options[13].Set("K");Save(path);Load(path);
                if(Command().EnvironmentVariables["VPN3_KEYS_SHOOT"]!="74"||Command().EnvironmentVariables["TC4_LINK_INPUT"]!="K")return 6;
                Banks[1][0].Set("53");if(Unique())return 7;
                File.WriteAllLines(path,new[]{"card=bad","VPN3_RESOLUTION=bad","PATH=untrusted"});
                Load(path);
                if(Direct(none,null,false)||Command().Arguments!="TST2"||Command().EnvironmentVariables["VPN3_RESOLUTION"]!="720p")return 4;
                if(!CheckPreferences(path))return 10;
                TestArcade(win,root,path);
                File.WriteAllText(path,"");Load(path);
                SoloP2.IsChecked=true;
                CheckHome(win,root);
                OpenPair(win,true,root);CheckProfiles(win,root);
                return 0;
            }
            // A hidden campaign supplies its board explicitly and never uses
            // or writes the user's profile. Direct Start otherwise recalls it.
            if(hidden && args.Length==1 && Options[0].Values.Contains(args[0])){
                Options[0].Set(args[0]);
            }else Load(FileName);
            RefreshHome();
            if(args.Contains("--settings"))ShowPage(2);
            if(Direct(args,Environment.GetEnvironmentVariable("SVEA_LAUNCH_MODE"),
                      !hidden&&(Keyboard.Modifiers&ModifierKeys.Shift)!=0))return Startup.Value=="local"?RunLocal():Launch(false);
            if(hidden)return 5;
            return app.Run(win);
        }catch(Exception e){if(!test&&!hidden)MessageBox.Show(e.GetBaseException().Message,"Time Crisis 3");else Console.Error.WriteLine(e);return 1;}
    }
}

internal static class SveaTitleBar
{
    // Windows uses COLORREF (BGR). Keep native system buttons and hit testing.
    [System.Runtime.InteropServices.DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(System.IntPtr hwnd, int attribute, ref int value, int bytes);
    public static int LastResult = int.MinValue;
    public static void Apply(System.IntPtr hwnd, bool contrast)
    {
        if (hwnd == System.IntPtr.Zero) return;
        try {
            int dark = contrast ? 0 : 1;
            int caption = contrast ? -1 : 0x140502;
            int text = contrast ? -1 : 0xFFFAF8;
            int border = contrast ? -1 : 0x543C26;
            DwmSetWindowAttribute(hwnd, 20, ref dark, 4);
            LastResult = DwmSetWindowAttribute(hwnd, 35, ref caption, 4)
                       | DwmSetWindowAttribute(hwnd, 36, ref text, 4)
                       | DwmSetWindowAttribute(hwnd, 34, ref border, 4);
        } catch (System.DllNotFoundException) {
        } catch (System.EntryPointNotFoundException) {}
    }
    internal static void Attach(System.Windows.Window window)
    {
        System.Action update = delegate {
            Apply(new System.Windows.Interop.WindowInteropHelper(window).Handle,
                  System.Windows.SystemParameters.HighContrast);
        };
        System.ComponentModel.PropertyChangedEventHandler changed = delegate(object sender, System.ComponentModel.PropertyChangedEventArgs e) {
            if (e.PropertyName == "HighContrast") update();
        };
        window.SourceInitialized += delegate {
            update();
            System.Windows.SystemParameters.StaticPropertyChanged += changed;
        };
        window.Closed += delegate { System.Windows.SystemParameters.StaticPropertyChanged -= changed; };
    }
}
