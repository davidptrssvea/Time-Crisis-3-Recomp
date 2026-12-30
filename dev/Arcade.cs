using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

sealed partial class Tc3 {
    // One operator setup per board, independent of the seat and input profile.
    static readonly string[] Levels={"A   Very easy","B   Easy","C   Medium","D   Hard","E   Very hard"};
    static string Factory(string board)=>board=="TST1"?"042":"043";
    static readonly Dictionary<string,string> Rules=new[]{"TST1","TST2","TST3"}.ToDictionary(x=>x,Factory);
    static readonly string[] Localizations={"English","Français","Español","Deutsch"};
    static string DefaultLanguage(string card)=>card=="TST1"?"0":"1";
    static readonly Dictionary<string,string> Languages=new[]{"TST1","TST2","TST3"}.ToDictionary(x=>x,DefaultLanguage);
    static string Language=>Languages[Options[0].Value];
    static string Rule=>Rules[Options[0].Value];
    internal static bool ValidRule(string code)=>code!=null && code.Length==3 && (code[0]=='0'||code[0]=='1')
        && code[1]>='1' && code[1]<='9' && code[2]>='0' && code[2]<='4';
    static void DefaultsForBoards(){
        foreach(string card in Options[0].Values){Rules[card]=Factory(card);Languages[card]=DefaultLanguage(card);}
    }
    static void ReadRule(string line){
        if(line.StartsWith("language.")){
            var pair=line.Substring(9).Split('=');
            if(pair.Length==2 && (pair[0]=="TST2"||pair[0]=="TST3") && pair[1].Length==1 && pair[1][0]>='1' && pair[1][0]<='4')
                Languages[pair[0]]=pair[1];
            return;
        }
        if(!line.StartsWith("arcade."))return;
        var fields=line.Substring(7).Split('=');
        if(fields.Length==2 && Rules.ContainsKey(fields[0]) && ValidRule(fields[1]))
            Rules[fields[0]]=fields[1];
    }
    static TextBlock StartHint;
    static void UpdateHint(){
        if(StartHint==null || Options[0].Combo.SelectedIndex<0)return;
        StartHint.Text=(Rule[0]=='1'?"Free Play. Press Enter or 1.":"Insert two credits with 5, then press Enter or 1.")+" Shoot Solo Play.";
    }
    static ProcessStartInfo ServiceCommand(string scratch){
        var run=Command();
        var e=run.EnvironmentVariables;
        e.Remove("TC3_SOLO_P2");
        e["TC4_OPERATOR_TEST"]="1";
        e["TC3_CHAPTER"]="0";e["TC3_WIDE"]="0";e["VPN3_HD_UI"]="0";
        e["VPN3_ASPECT_RATIO"]="4:3";e["TC4_LINK_INPUT"]="m";
        e["VPN3_CABINET_OUTPUTS"]="0";e["VPN3_ARCADE_SRAM"]=scratch;
        return run;
    }
    static void Service(Window owner){
        string scratch=Path.Combine(Path.GetTempPath(),"tc3-test-"+Guid.NewGuid().ToString("N")+".bin");
        try{
            using(var game=Process.Start(ServiceCommand(scratch))){
                owner.Hide();
                game.WaitForExit();
                if(game.ExitCode!=0)throw new IOException("The test menu could not start.");
            }
        }finally{
            owner.Show();owner.Activate();
            if(File.Exists(scratch))File.Delete(scratch);
        }
    }
    static void Arcade(Window owner,string capture=null){
        string card=Options[0].Value;
        var box=new StackPanel{Margin=new Thickness(24)};
        var view=new ScrollViewer{Content=box,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Color("081323")};
        var win=new Window{Title="Time Crisis 3   •   Arcade settings",Background=Color("081323"),
            Width=Math.Min(620,SystemParameters.WorkArea.Width),Height=Math.Min(620,SystemParameters.WorkArea.Height),
            Content=view,WindowStartupLocation=WindowStartupLocation.CenterOwner};
        SveaTitleBar.Attach(win);
        box.Children.Add(Text(card+"    /    OPERATOR",15,"5CE5FA",true));
        box.Children.Add(Text("Arcade settings",26,"FFFFFF",true));
        box.Children.Add(Text("These rules apply to Solo and both players in local co-op. The LAN host sets the rules for both players.",15,"DCE3F3"));
        Func<string,string[],ComboBox> row=(title,choices)=>{
            var panel=new DockPanel{Margin=new Thickness(0,6,0,4)};
            var label=Text(title,16,"FFFFFF");label.Width=186;panel.Children.Add(label);
            var combo=new ComboBox{ItemsSource=choices,Height=33,FontSize=15,Padding=new Thickness(8,4,0,0)};
            System.Windows.Automation.AutomationProperties.SetName(combo,title);
            panel.Children.Add(combo);box.Children.Add(panel);return combo;
        };
        var free=row("Credits",new[]{"Coins   /   2 to start, 1 to continue","Free Play"});
        var difficulty=row("Difficulty",Levels);
        var life=row("Starting life",Enumerable.Range(1,9).Select(x=>x.ToString()).ToArray());
        Action<string> show=v=>{free.SelectedIndex=v[0]-'0';difficulty.SelectedIndex=v[2]-'0';life.SelectedIndex=v[1]-'1';};
        bool fixedLanguage=card=="TST1";
        var language=row("Game language",fixedLanguage?new[]{"Japanese (fixed)"}:Localizations);
        language.IsEnabled=!fixedLanguage;
        language.SelectedIndex=fixedLanguage?0:Language[0]-'1';
        box.Children.Add(Text("The weapon tutorial uses this language on this PC. Some game screens, the launcher and the TEST menu stay in English.",14,"DCE3F3"));
        show(Rule);
        box.Children.Add(Text("SERVICE MENU",14,"5CE5FA",true));
        box.Children.Add(Text("Opens one cabinet in TEST mode. Use ↑ and ↓ to select, Enter to edit or confirm. Press Esc and choose Quit Game to return.",15,"DCE3F3"));
        box.Children.Add(Text("Changes inside TEST are temporary. Save permanent rules here.",14,"F6CB61",true));
        var buttons=new UniformGrid{Columns=3,Margin=new Thickness(0,14,0,0)};
        box.Children.Add(buttons);
        Action<string,bool,Action> add=(title,main,action)=>{
            var b=new Button{Content=title,FontSize=15,Height=40,Margin=new Thickness(0,0,6,0),
                Background=Color(main?"5CE5FA":"1B304B"),Foreground=Color(main?"001024":"FFFFFF"),BorderThickness=new Thickness(0)};
            b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(win,ex.Message,win.Title);}};
            buttons.Children.Add(b);
        };
        bool service=false;
        Action<bool> apply=open=>{
            string old=Rule,oldLanguage=Language;
            Rules[card]=""+free.SelectedIndex+(life.SelectedIndex+1)+difficulty.SelectedIndex;
            Languages[card]=fixedLanguage?"0":(language.SelectedIndex+1).ToString();
            try{Save(FileName);}catch{Rules[card]=old;Languages[card]=oldLanguage;throw;}
            UpdateHint();service=open;win.DialogResult=true;
        };
        add("Board defaults",false,()=>{show(Factory(card));language.SelectedIndex=0;});
        add("Save + open TEST",false,()=>apply(true));
        add("Save rules",true,()=>apply(false));
        win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && !free.IsDropDownOpen && !life.IsDropDownOpen && !difficulty.IsDropDownOpen && !language.IsDropDownOpen)win.Close();};
        if(capture==null){
            win.Owner=owner;win.ShowDialog();
            if(service)try{Service(owner);}catch(Exception ex){MessageBox.Show(owner,ex.Message,owner.Title);}
            return;
        }
        view.Measure(new Size(610,570));view.Arrange(new Rect(0,0,610,570));view.UpdateLayout();
        var bmp=new RenderTargetBitmap(610,570,96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
        using(var f=File.Create(Path.Combine(capture,"arcade.png")))enc.Save(f);
    }
    static void TestArcade(Window owner,string root,string path){
        Rules["TST1"]="110";Rules["TST2"]="174";Rules["TST3"]="092";
        Languages["TST2"]="2";Languages["TST3"]="4";
        Save(path);DefaultsForBoards();Load(path);
        foreach(var card in Options[0].Values){
            Options[0].Set(card);
            string expected=card=="TST1"?"110":card=="TST2"?"174":"092";
            string lang=card=="TST1"?"0":card=="TST2"?"2":"4";
            foreach(var run in new[]{Command(),Cabinet(true,0,null,true),Cabinet(true,1,null,true),Cabinet(false,1,null,true)}){
                if(run.EnvironmentVariables["TC3_LANGUAGE"]!=lang || run.EnvironmentVariables["TC3_ARCADE"]!=expected || run.EnvironmentVariables["TC4_OPERATOR_TEST"]!=null)
                    throw new InvalidDataException("Incorrect arcade settings.");
            }
            var e=ServiceCommand(path).EnvironmentVariables;
            if(e["TC3_LANGUAGE"]!=lang||e["TC4_OPERATOR_TEST"]!="1"||e["TC3_ARCADE"]!=expected||e["TC3_CHAPTER"]!="0"||
               e["TC4_LINK_ID"]!=null||e["VPN3_CABINET_OUTPUTS"]!="0")throw new InvalidDataException("Unexpected service mode.");
        }
        Options[0].Set("TST2");Arcade(owner,root);
        File.WriteAllLines(path,new[]{"arcade.TST1=104","arcade.TST2=299","arcade.TST3=14x","language.TST1=4","language.TST2=5","language.TST3=12"});
        Load(path);
        if(Languages.Any(x=>x.Value!=DefaultLanguage(x.Key))||Rules.Any(x=>x.Value!=Factory(x.Key)))throw new InvalidDataException("Invalid rules.");
    }
}
