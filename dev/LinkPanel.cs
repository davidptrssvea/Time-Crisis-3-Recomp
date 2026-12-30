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
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;

sealed partial class Tc3 {
    static Option Local(string key,string caption,string values,string names=null)=>new Option("pair."+key,caption,values,names);
    static readonly Option[] PairOptions={
        Local("mode","Local controls","Kk|rr|ss|dd|12|mk|m1|1m","Shared keyboard|Two light guns|Two Sinden guns|Two mice|Two gamepads|Mouse + keyboard P2|Mouse + gamepad|Gamepad + mouse"),
        Local("display","Layout","fit|fill|windows|borderless","Split-screen · Fit|Split-screen · Fill|Separate windows|Tiled borderless"),
        Local("volume","P2 volume  %",Range(0,100,5,70)),
        Local("full","4K split raster","0|1","3×  Standard|5×  Full"),
        Local("outputs","Cabinet outputs","0|1","Off|MAME / TCP 8000"),
        Local("border","Local border","auto|0|50|100|150","Use main setting|Auto for Sinden|Thin|Standard|Thick"),
        Local("axis1","P1 gun axes","0|2|4|6|1|3|5|7","Normal|Invert X|Invert Y|Invert both|Swap X/Y|Swap + invert X|Swap + invert Y|Swap + invert both"),
        Local("axis2","P2 gun axes","0|2|4|6|1|3|5|7","Normal|Invert X|Invert Y|Invert both|Swap X/Y|Swap + invert X|Swap + invert Y|Swap + invert both"),
        Local("sight2","P2 crosshair","red-square|blue-circle|standard|high-contrast|off|custom","Red square|Blue circle|Standard|High contrast|Off|Custom PNG"),
        Local("sensitivity2","P2 sensitivity  %",Range(10,300,10,100)),
        Local("x2","P2 aim offset X",Range(-64,64,1,0)),
        Local("y2","P2 aim offset Y",Range(-64,64,1,0)),
        Local("size2","P2 sight size  %",Range(50,250,10,100)),
        Local("thick2","P2 thickness  %",Range(50,300,10,100))
    };
    static string PairValue(string key)=>PairOptions.First(o=>o.Key=="pair."+key).Value;
    static void InitPair(){
        foreach(var o in PairOptions){
            o.Combo=new ComboBox{ItemsSource=o.Names,SelectedIndex=0,Height=30,FontSize=14,Padding=new Thickness(5,3,0,0),MaxDropDownHeight=270};
            System.Windows.Automation.AutomationProperties.SetName(o.Combo,o.Caption);
        }
    }
    static ProcessStartInfo Cabinet(bool local,int role,string suite=null,bool dry=false){
        var run=Command();
        var e=run.EnvironmentVariables;
        e.Remove("TC3_SOLO_P2");
        if(e["TC3_WIDE"]=="2")e["TC3_WIDE"]="1";
        if((e["VPN3_RESOLUTION"]??"").StartsWith("uw"))e["VPN3_RESOLUTION"]="1080p";
        var board=Options[0].Value;
        var folder=Path.Combine(Root,"profiles",board,local?"local":"lan","P"+(role+1));
        if(suite!=null)folder=Path.Combine(Root,"qa",suite+(role+1));
        if(!dry)Directory.CreateDirectory(folder);
        e["VPN3_ARCADE_SRAM"]=Path.Combine(folder,"sram.bin");
        e["PS2X_KZGS_CACHE"]=Path.Combine(folder,"cache");
        if(!dry)Directory.CreateDirectory(e["PS2X_KZGS_CACHE"]);
        e["VPN3_SCREENSHOT_DIR"]=Path.Combine(folder,"screenshots");
        if(!dry)Directory.CreateDirectory(e["VPN3_SCREENSHOT_DIR"]);
        e["VPN3_CABINET_OUTPUTS"]=PairValue("outputs");
        if(!local && role==1)e["TC4_GUN_AXES"]=PairValue("axis2");
        if(local){
            e.Remove("TC4_GUN_AXES");
            e["TC4_LINK_LOCAL"]="1";
            string layout=PairValue("display");
            e["VPN3_WINDOW_MODE"]=layout=="windows"?"2":"0";
            if(layout=="fit"||layout=="fill"){
                e["TC4_SPLIT_SCREEN"]=layout;
                if(PairValue("full")=="1")e["TC4_FULL_RASTER"]="1";
                if(layout=="fit" && File.Exists(Bezel))e["TC4_BEZEL"]=Bezel;
            }
            var control=PairValue("mode")[role].ToString();
            // Lowercase k in the TC4 DLL also accepts the first gamepad.
            e["TC4_LINK_INPUT"]=control=="k"?"K":control;
            if(control=="s"||control=="r")e["TC4_GUN_AXES"]=PairValue(role==0?"axis1":"axis2");
            if(PairValue("border")!="auto")e["VPN3_SINDEN_BORDER"]=PairValue("border");
            if(role==1){
                foreach(var k in e.Keys.Cast<string>().Where(k=>k.StartsWith("VPN3_KEYS_")).ToArray())e.Remove(k);
                foreach(var o in Banks[2])e["VPN3_KEYS_"+o.Key.Substring("P2_".Length)]=o.Value;
                // A desktop mouse keeps the user's credit and start bindings on either side.
                if(control!="m"){e["VPN3_BIND_COIN"]="54";e["VPN3_BIND_START"]="50";}
                e.Remove("VPN3_CUSTOM_CROSSHAIR");
                if(e["VPN3_P2_CUSTOM_CROSSHAIR"]!=null)e["VPN3_CUSTOM_CROSSHAIR"]=e["VPN3_P2_CUSTOM_CROSSHAIR"];
                e["VPN3_VOLUME_MASTER"]=PairValue("volume");
                e["VPN3_SIGHT"]=PairValue("sight2");e["VPN3_SENSITIVITY"]=PairValue("sensitivity2");
                e["VPN3_SIGHT_SIZE"]=PairValue("size2");e["VPN3_SIGHT_THICKNESS"]=PairValue("thick2");
                e["VPN3_MOUSE_AIM_OFFSET_X"]=PairValue("x2");e["VPN3_MOUSE_AIM_OFFSET_Y"]=PairValue("y2");
            }
        }
        if(suite!=null){
            if(e["VPN3_HIDDEN_PROBE"]!="1")throw new InvalidOperationException();
            if(File.Exists(Path.Combine(folder,"test.log")))throw new IOException("Use a new suite name.");

            if(Path.GetFileName(System.Reflection.Assembly.GetExecutingAssembly().Location)=="tc3-launcher-test.exe")
                run.FileName=Path.Combine(Root,"pair.exe");
            if(e["TC3_QA_CONTROLS_TEST"]=="1")e["VPN3_PEDAL_HIDE"]=role==1?"1":"0";
            e["VPN3_CAPTURE_DIR"]=folder;e["VPN3_TEST_PRESENT_SIZE"]="1";
            e["VPN3_RESOLUTION_CAPTURE_TICK"]="2820";e["VPN3_TEST_SIGHT"]="1";
            e["TC3_TEST"]="550";e["TC3_ROUTE"]="1";e["TC3_X"]=role==0?"380":"655";e["TC3_Y"]="77";
            e["TC4_TEST_CAPTURE_FRAMES"]="760,900,1040,1200,1550,1900,2100,2350,2600,2800,3200,3500,4000,4700,5200";
            e["VPN3_STOP_TICK"]=e["TC3_QA_LIMIT"]??"4100";
            if(e["TC3_QA_ROUTE"]=="1"){
                e["TC3_PRACTICE"]="1";e["TC3_STOP_END"]="1";
                e["TC4_TEST_CAPTURE_FRAMES"]+=","+String.Join(",",Enumerable.Range(6,140).Select(x=>x*1000));
            }
            if(role==1 && e["TC3_QA_EARLY_EXIT"]=="1")e["VPN3_STOP_TICK"]="2400";
            if(e["TC3_QA_PLAN"]!=null){e["TC3_PRACTICE"]="1";e["TC4_TEST_CHAPTER_TAB"]="1";}
            if(role==0 && e["TC3_QA_PEER_PAUSE"]=="1")e["VPN3_TEST_PAUSE_TICK"]=e["TC3_QA_PLAN"]!=null?"1200":"2470";
            if(e["TC3_QA_PROFILE"]!=null && e["TC3_QA_EDIT"]=="1"){
                e["TC3_QA_PEER_PAUSE"]="1";
                e["VPN3_TEST_PAUSE_TICK"]=role==0?"740":"1060";
                e["VPN3_TEST_PAUSE_RESOLUTION"]="1";
                e["TC3_TEST_TAB"]=role==0?"Keys":"Pad";
            }
            e["TC4_QA_VBLANK_SPEED"]=e["VPN3_TEST_HOST_AUDIO"]=="1"?"1":"4";
            e["VPN3_NO_CAPTURE"]="1";e["PS2X_PERF_LOG"]="1";
            e["VPN3_CABINET_OUTPUTS"]=local && e["TC3_QA_OUTPUTS"]=="1"?"1":"0";
        }
        return run;
    }
    static string[] LocalKeys(int player,string root){
        string board=Options[0].Value;
        int bank=player==1?2:PairValue("mode")=="Kk"?1:0;
        var defaults=Banks[bank].Where(o=>!o.Key.EndsWith("FULLSCREEN")&&!o.Key.EndsWith("SCREENSHOT"))
            .ToDictionary(o=>o.Key.Replace("P2_","VPN3_KEYS_"),o=>o.Value);
        if(root!=null){
            foreach(var entry in Entries(ProfilePath(root,board,player+1,true))){
                var parts=entry.Split('=');
                if(parts.Length==2 && defaults.ContainsKey(parts[0]) && Int32.TryParse(parts[1],out int id) && Keys.ContainsKey(id))
                    defaults[parts[0]]=parts[1];
            }
        }
        return defaults.Values.Where(v=>v!="0").ToArray();
    }
    static void CheckLocal(string root=null){
        string mode=PairValue("mode");
        if(mode!="Kk" && mode!="mk")return;
        if(LocalKeys(0,root).Intersect(LocalKeys(1,root)).Any())
            throw new IOException("Give the two players different keys. Check Bindings or reset the saved controls under Profiles.");
    }
    static bool CheckPreferences(string path){
        Startup.Set("local");
        Banks[2][0].Set("75");
        PairOptions.First(o=>o.Key=="pair.volume").Set("35");
        PairOptions.First(o=>o.Key=="pair.axis2").Set("4");
        foreach(var mode in PairOptions[0].Values)foreach(var layout in PairOptions[1].Values){
            PairOptions[0].Set(mode);PairOptions[1].Set(layout);
            Save(path);Startup.Set("");PairOptions[0].Set("");PairOptions[1].Set("");Load(path);
            if(Startup.Value!="local" || PairValue("mode")!=mode || PairValue("display")!=layout ||
               !Direct(Array.Empty<string>(),null,false) || Direct(Array.Empty<string>(),null,true))return false;
            CheckLocal();
            var a=Cabinet(true,0,null,true).EnvironmentVariables;
            var b=Cabinet(true,1,null,true).EnvironmentVariables;
            if(a["TC4_LINK_INPUT"]!=mode[0].ToString()||b["TC4_LINK_INPUT"]!=(mode[1]=='k'?"K":mode[1].ToString()) ||
               b["VPN3_KEYS_SHOOT"]!="75"||a["VPN3_KEYS_SHOOT"]!="341"||b["VPN3_VOLUME_MASTER"]!="35" ||
               a["VPN3_ARCADE_SRAM"]==b["VPN3_ARCADE_SRAM"] || a["PS2X_KZGS_CACHE"]==b["PS2X_KZGS_CACHE"] ||
               b["TC4_SPLIT_SCREEN"]!=((layout=="fit"||layout=="fill")?layout:null) ||
               b["TC4_GUN_AXES"]!=((mode=="ss"||mode=="rr")?"4":null))return false;
            if((mode=="m1" || mode=="1m")){
                var mouse=mode=="m1"?a:b;
                if(mouse["VPN3_BIND_START"]!="257" || mouse["VPN3_BIND_COIN"]!="53" ||
                   mouse["VPN3_BIND_SHOOT"]!="-1" || mouse["VPN3_BIND_RELOAD"]!="-2" ||
                   CabinetPair.MouseSeat(a["TC4_LINK_INPUT"],b["TC4_LINK_INPUT"])!=(mode=="m1"?0:1))return false;
            }
            var lan=Cabinet(false,1,null,true).EnvironmentVariables;
            if(lan["TC4_GUN_AXES"]!="4"||lan["TC3_P2_SHOOT"]!="75"||lan["TC4_SPLIT_SCREEN"]!=null||lan["TC4_LINK_LOCAL"]!=null||
               lan["VPN3_ARCADE_SRAM"]==b["VPN3_ARCADE_SRAM"]||lan["VPN3_VOLUME_MASTER"]!="70")return false;
        }
        PairOptions[0].Set("Kk");Banks[2][0].Set("341");
        try{CheckLocal();return false;}catch(IOException){return true;}
    }
    static int RunLocal(string suite=null){
        string id=Environment.GetEnvironmentVariable("TC3_QA_PROFILE");
        string root=suite==null?Root:String.IsNullOrEmpty(id) || !id.All(Char.IsLetterOrDigit)?null:Path.Combine(Root,"qa",id);
        CheckLocal(root);
        var a=Cabinet(true,0,suite);var b=Cabinet(true,1,suite);
        if(PairValue("mode")=="Kk" || PairValue("mode")=="mk"){
            a.EnvironmentVariables["TC3_PEER_KEYS"]=","+String.Join(",",LocalKeys(1,root))+",";
            b.EnvironmentVariables["TC3_PEER_KEYS"]=","+String.Join(",",LocalKeys(0,root))+",";
        }
        using(var session=new CabinetPair())return session.Local(a,b);
    }
    static int CheckLink(string[] args){
        if(args.Length<4||args[1].Length<2||!args[1].All(Char.IsLetterOrDigit))return 2;
        string suite=args[1],mode=args[3];
        Options[0].Set(args[2]);
        var rule=Environment.GetEnvironmentVariable("TC3_QA_RULES");
        if(rule!=null){
            if(!ValidRule(rule))return 2;
            Rules[args[2]]=mode=="join"?(rule=="041"?"193":"041"):rule;
        }
        Chapter.Set(mode=="join"?"0":Environment.GetEnvironmentVariable("TC3_QA_CHAPTER"));
        if(Environment.GetEnvironmentVariable("TC3_QA_WIDE")=="1")Options[3].Set("wide");
        Options[12].Set(Environment.GetEnvironmentVariable("TC3_QA_HD"));
        Options.Single(o=>o.Key=="TC4_LOW_LATENCY").Set(Environment.GetEnvironmentVariable("TC3_QA_LOW_LATENCY"));
        var controls=Environment.GetEnvironmentVariable("TC3_QA_CONTROLS")??"ss";
        if(!PairOptions[0].Values.Contains(controls))return 2;
        PairOptions[0].Set(controls);PairOptions[1].Set(mode);
        if(mode=="fit"||mode=="fill"||mode=="windows"||mode=="borderless")return RunLocal(suite);
        if(mode!="host" && mode!="join")return 2;
        var first=mode=="host";
        var run=Cabinet(false,first?0:1,suite);
        using(var client=CabinetPair.Open(first,IPAddress.Loopback,CancellationToken.None)){
            var key=CabinetPair.Pair(client,first?0:1,args[4],run.Arguments);
            using(var session=new CabinetPair())return session.Lan(run,first?0:1,client,key);
        }
    }
    static string PairingFile(string board,string mode){
        return Path.Combine(board=="TST2"?Root:Path.Combine(Root,board),mode=="ss"?"sinden-pair.bin":"raw-pair.bin");
    }
    static string Bezel="";
    static void OpenPair(Window owner,bool test,string root=null,bool lan=false){
        var dialog=new Window{Title="Time Crisis 3   •   Link Play",Background=Color("081323"),
            Width=Math.Min(1090,SystemParameters.WorkArea.Width),Height=Math.Min(733,SystemParameters.WorkArea.Height),
            WindowStartupLocation=WindowStartupLocation.CenterOwner,MinWidth=550,MinHeight=400,FontFamily=new FontFamily("Segoe UI")};
        SveaTitleBar.Attach(dialog);
        if(!test)dialog.Owner=owner;
        var grid=new Grid{Width=1040,Height=670,Background=Color("081323")};
        grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(676)});
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        var left=new StackPanel{Margin=new Thickness(23,14,20,12)};
        var right=new StackPanel{Margin=new Thickness(18,14,20,12)};
        var box=new Border{Child=right,Background=Color("0D2039")};Grid.SetColumn(box,1);
        grid.Children.Add(left);grid.Children.Add(box);
        dialog.Content=new Viewbox{Child=grid};
        Func<string,bool,Button> button=(value,main)=>new Button{Content=value,Height=39,Margin=new Thickness(0,6,8,4),
            FontWeight=FontWeights.SemiBold,FontSize=15,Background=Color(main?"5CE5FA":"1B3654"),Foreground=Color(main?"001024":"FFFFFF"),BorderThickness=new Thickness(0)};
        left.Children.Add(Text("TIME CRISIS 3     /     "+Options[0].Names[Options[0].Combo.SelectedIndex],14,"5CE5FA",true));
        left.Children.Add(Text("Local co-op",27,"FFFFFF",true));
        left.Children.Add(Text("Start chapter    "+Chapter.Names[Chapter.Combo.SelectedIndex]+"     /     F10 to arrange both windows during play.",15,"DCE3F3"));
        var fields=new UniformGrid{Columns=2,Margin=new Thickness(0,6,0,4)};
        left.Children.Add(fields);
        foreach(var o in PairOptions){
            var line=new DockPanel{Margin=new Thickness(0,3,14,4)};
            var title=Text(o.Caption,14,"F4F7FF");title.Width=125;line.Children.Add(title);
            line.Children.Add(o.Combo);fields.Children.Add(line);
        }
        var imageRow=new DockPanel();
        var pick=button("Background…",false);pick.Width=130;
        var remove=button("Clear",false);remove.Width=72;
        var imageName=Text("",14,"C4D5E9");imageName.Margin=new Thickness(0,14,0,0);
        imageName.TextWrapping=TextWrapping.NoWrap;imageName.TextTrimming=TextTrimming.CharacterEllipsis;
        Action show=()=>imageName.Text=File.Exists(Bezel)?Path.GetFileName(Bezel):"Fit uses black bars by default.";
        var reset=button("Pair guns again",false);
        reset.Width=153;DockPanel.SetDock(reset,Dock.Right);
        show();imageRow.Children.Add(pick);imageRow.Children.Add(remove);imageRow.Children.Add(reset);imageRow.Children.Add(imageName);
        left.Children.Add(imageRow);
        pick.Click+=(s,e)=>{
            var select=new Microsoft.Win32.OpenFileDialog{Filter="Cabinet art|*.png;*.bmp;*.jpg;*.jpeg",CheckFileExists=true};
            if(select.ShowDialog(dialog)==true){Bezel=select.FileName;show();}
        };
        remove.Click+=(s,e)=>{Bezel="";show();};
        var hint=Text("",14,"C7E2FF");hint.Height=44;
        Action update=()=>{
            var mode=PairValue("mode");
            reset.Visibility=mode=="rr"||mode=="ss"?Visibility.Visible:Visibility.Collapsed;
            reset.ToolTip="Reset the saved gun order for this board and gun type.";
            hint.Text=mode=="ss"||mode=="rr"?"Pair P1 first, then P2. Esc > Input Test. Hold each pedal for 1.5 s to calibrate. F9 tests recoil when outputs are on.":
                mode=="dd"?"Click the first mouse to pair P1, then click the other mouse for P2.":
                mode=="Kk"?"P1  WASD, left Ctrl / Shift, 5 and Enter.    P2  arrows, right Ctrl / Shift, 6 and 2. Change keys under Bindings.":
                mode=="12"?"Use separate controllers. Each player aims with a stick and fires with RT or A.":
                mode=="mk"?"P1 uses the mouse. P2 uses arrows, right Ctrl / Shift, 6 and 2.":
                (mode=="m1"?"P1 mouse, P2 gamepad. ":"P1 gamepad, P2 mouse. ")+
                "Use 5 and Enter for the mouse, View and Start for the first pad. Shoot and pedal with left/right click or RT/LT.";
        };
        reset.Click+=(s,e)=>{
            var file=PairingFile(Options[0].Value,PairValue("mode"));
            if(!File.Exists(file)){
                hint.Text="No pair saved for this board. Start local play, then pull the trigger on P1 and P2 in that order.";
                return;
            }
            if(MessageBox.Show(dialog,"Pair the guns again next time you play? The previous assignments will be backed up for this board.",
                    dialog.Title,MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
            try{
                if(File.Exists(file))File.Move(file,file+"."+DateTime.UtcNow.Ticks+".bak");
                update();
            }catch(IOException ex){hint.Text=ex.Message;}catch(UnauthorizedAccessException ex){hint.Text=ex.Message;}
        };
        SelectionChangedEventHandler change=(s,e)=>update();
        PairOptions[0].Combo.SelectionChanged+=change;update();left.Children.Add(hint);
        left.Children.Add(Text((Rule[0]=='1'?"Free Play":"Two credits per player")+"   /   "+Levels[Rule[2]-'0']+"   /   Life "+Rule[1]+
            "\nPress Start, then shoot Link Play on both screens.",15,"F6CB61",true));
        var actions=new UniformGrid{Columns=3};left.Children.Add(actions);
        var back=button("Back",false);var save=button("Save settings",false);var play=button("PLAY LOCAL",true);
        actions.Children.Add(back);actions.Children.Add(save);actions.Children.Add(play);
        right.Children.Add(Text("LINK PLAY     /     TWO PCs",14,"5CE5FA",true));
        right.Children.Add(Text("LAN",27,"FFFFFF",true));
        right.Children.Add(Text("Use the same build and board on both PCs. P1 selects the chapter for both players.",15,"DCE3F3"));
        right.Children.Add(Text("P1   /   HOST",15,"5CE5FA",true));
        var ips=new ComboBox{Height=30,FontSize=15,Margin=new Thickness(0,0,8,3)};
        var list=test?new string[]{"Local IPv4 address"}:NetworkInterface.GetAllNetworkInterfaces()
            .Where(n=>n.OperationalStatus==OperationalStatus.Up && n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
            .SelectMany(n=>n.GetIPProperties().UnicastAddresses.Select(a=>a.Address))
            .Where(CabinetPair.Private).Select(ip=>ip.ToString()).Distinct().ToArray();
        ips.ItemsSource=list;ips.SelectedIndex=list.Length>0?0:-1;right.Children.Add(ips);
        var pin=Text("Host sets arcade rules and start chapter.",14,"F6CB61",true);right.Children.Add(pin);
        var host=button("Host LAN",false);right.Children.Add(host);
        right.Children.Add(Text("P2   /   JOIN",15,"5CE5FA",true));
        var address=new TextBox{Height=31,FontSize=15,Padding=new Thickness(5,2,0,0),Margin=new Thickness(0,0,8,3)};
        var code=new TextBox{Height=31,FontSize=15,Padding=new Thickness(5,2,0,0),Margin=new Thickness(0,0,8,3),MaxLength=12,CharacterCasing=CharacterCasing.Upper};
        right.Children.Add(Text("Host IPv4 address",14,"DCE3F3"));right.Children.Add(address);
        right.Children.Add(Text("Connection code",14,"DCE3F3"));right.Children.Add(code);
        var join=button("Join LAN",true);right.Children.Add(join);
        var note=Text("Use a trusted private network. TCP port 24630. Cabinet outputs apply to all modes.",14,"C7E2FF");
        right.Children.Add(note);
        var cancel=button("Cancel connection",false);cancel.Visibility=Visibility.Hidden;right.Children.Add(cancel);
        var original=PairOptions.ToDictionary(o=>o,o=>o.Value);var oldBezel=Bezel;
        bool saved=false,started=false;
        CancellationTokenSource busy=null;
        dialog.Closing+=(s,e)=>{if(busy!=null){e.Cancel=true;busy.Cancel();}};
        dialog.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!PairOptions.Any(o=>o.Combo.IsDropDownOpen))dialog.Close();};
        cancel.Click+=(s,e)=>busy?.Cancel();
        back.Click+=(s,e)=>dialog.Close();
        save.Click+=(s,e)=>{try{Save(FileName);saved=true;dialog.Close();}catch(Exception ex){note.Text=ex.Message;}};
        play.Click+=(s,e)=>{
            try{
                CheckLocal(Root);
                Save(FileName);saved=true;
                dialog.Hide();owner.Hide();
                if(RunLocal()!=0)throw new IOException("A cabinet exited unexpectedly. Check the game files.");
                started=true;
            }catch(Exception ex){if(!dialog.IsVisible)owner.Show();MessageBox.Show(ex.Message,dialog.Title);}
        };
        Func<bool,Task> connect=async first=>{
            var cts=busy=new CancellationTokenSource();
            host.IsEnabled=join.IsEnabled=left.IsEnabled=ips.IsEnabled=address.IsEnabled=code.IsEnabled=false;
            cancel.Visibility=Visibility.Visible;
            try{
                string secret=first?CabinetPair.NewCode():code.Text.Trim();
                if(!IPAddress.TryParse(first?ips.SelectedItem as string:address.Text.Trim(),out var ip)||!CabinetPair.Private(ip)||IPAddress.IsLoopback(ip))
                    throw new IOException("Choose a private LAN address.");
                if(secret.Length!=12||secret.Any(x=>!Uri.IsHexDigit(x)))throw new IOException("Enter the host's 12-character code.");
                if(first)pin.Text="Connection code    "+secret;
                note.Text=first?"Waiting for P2. Share the address and code with the other player.":"Connecting to P1…";
                int role=first?0:1;
                string card=Options[0].Value;
                using(var client=await Task.Run(()=>CabinetPair.Open(first,ip,cts.Token))){
                    var key=await Task.Run(()=>CabinetPair.Pair(client,role,secret,card));
                    cts.Token.ThrowIfCancellationRequested();
                    Save(FileName);saved=true;
                    var command=Cabinet(false,role);
                    dialog.Hide();owner.Hide();
                    using(var session=new CabinetPair()){
                        if(session.Lan(command,role,client,key)!=0)throw new IOException("The game stopped unexpectedly.");
                    }
                    started=true;
                }
            }catch(Exception ex){
                string error=cts.IsCancellationRequested?"Connection cancelled.":ex.GetBaseException().Message;
                note.Text=error;
                if(!dialog.IsVisible){owner.Show();MessageBox.Show(error,dialog.Title);}
            }finally{
                pin.Text="Host sets arcade rules and start chapter.";
                cts.Dispose();busy=null;cancel.Visibility=Visibility.Hidden;
                host.IsEnabled=join.IsEnabled=left.IsEnabled=ips.IsEnabled=address.IsEnabled=code.IsEnabled=true;
            }
        };
        host.Click+=async(s,e)=>await connect(true);join.Click+=async(s,e)=>await connect(false);
        try{
            if(test){
                grid.Measure(new Size(1040,670));grid.Arrange(new Rect(0,0,1040,670));grid.UpdateLayout();
                var bmp=new RenderTargetBitmap(1040,670,96,96,PixelFormats.Pbgra32);bmp.Render(grid);
                var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                using(var f=File.Create(Path.Combine(root,"link.png")))enc.Save(f);
                foreach(var choice in new[]{"m1","1m","ss"}){
                    PairOptions[0].Set(choice);
                    grid.UpdateLayout();
                    if((reset.Visibility==Visibility.Visible)!=(choice=="ss"))throw new InvalidOperationException("Missing pairing button");
                    bmp=new RenderTargetBitmap(1040,670,96,96,PixelFormats.Pbgra32);bmp.Render(grid);
                    enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
                    using(var f=File.Create(Path.Combine(root,choice=="ss"?"guns.png":choice+".png")))enc.Save(f);
                }
            }else{
                dialog.Title=lan?"Time Crisis 3   •   LAN play":"Time Crisis 3   •   Local co-op";
                dialog.Loaded+=(s,e)=>{if(lan)address.Focus();else PairOptions[0].Combo.Focus();};
                dialog.ShowDialog();
            }
        }finally{
            PairOptions[0].Combo.SelectionChanged-=change;
            if(!saved){Bezel=oldBezel;foreach(var o in PairOptions)o.Set(original[o]);}
            foreach(var o in PairOptions)((Panel)o.Combo.Parent).Children.Remove(o.Combo);
            if(started)owner.Close();
        }
    }
}
