using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;

sealed partial class Tc3 {
    const string Accent="FFC75C", Paper="F9F9FF", Muted="C7C7D6", Edge="504E6D";
    static Action RefreshHome;
    static Action<int> ShowPage;
    static readonly ControlTemplate MenuButton=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
 <Border x:Name='surface' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='8'>
  <Grid><Border x:Name='hover' CornerRadius='7'/><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Grid>
 </Border>
 <ControlTemplate.Triggers>
  <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='hover' Property='Background' Value='#20FFFFFF'/></Trigger>
  <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='surface' Property='BorderBrush' Value='#FFCA68'/><Setter TargetName='surface' Property='BorderThickness' Value='2'/></Trigger>
  <Trigger Property='IsPressed' Value='True'><Setter TargetName='hover' Property='Background' Value='#36000000'/></Trigger>
  <Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.5'/></Trigger>
 </ControlTemplate.Triggers>
</ControlTemplate>");
    static readonly ControlTemplate Choice=(ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ComboBox'>
 <Grid>
  <ToggleButton x:Name='toggle' Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
   <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
    <Border x:Name='line' Background='#201F36' CornerRadius='6' BorderThickness='1' BorderBrush='#504E6D'>
     <Path Data='M0,0 L5,5 10,0' Stroke='#FFC75C' StrokeThickness='1.5' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,13,0'/>
    </Border>
    <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='line' Property='BorderBrush' Value='#FFC75C'/></Trigger></ControlTemplate.Triggers>
   </ControlTemplate></ToggleButton.Template>
  </ToggleButton>
  <ContentPresenter Content='{TemplateBinding SelectionBoxItem}' IsHitTestVisible='False' VerticalAlignment='Center' Margin='12,0,30,0'/>
  <Border x:Name='focus' CornerRadius='6' IsHitTestVisible='False' BorderThickness='2'/>
  <Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'>
   <Border Background='#201F36' BorderBrush='#75718A' BorderThickness='1' MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='{TemplateBinding MaxDropDownHeight}'>
    <ScrollViewer CanContentScroll='True' VerticalScrollBarVisibility='Auto'><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer>
   </Border>
  </Popup>
 </Grid>
 <ControlTemplate.Triggers><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter TargetName='focus' Property='BorderBrush' Value='#FFC75C'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate>");
    static string UserArt {
        get {
            var dir=Environment.GetEnvironmentVariable("SVEA_ARTWORK");
            if(String.IsNullOrWhiteSpace(dir))dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sveakungen Arcade","Artwork","tc3");
            return Path.Combine(dir,"launcher.png");
        }
    }
    static BitmapSource LoadArt(string path){
        using(var file=File.OpenRead(path)){
            var img=new BitmapImage();
            img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
            img.StreamSource=file;img.DecodePixelWidth=1600;img.EndInit();img.Freeze();return img;
        }
    }
    static void SetArt(string path){
        var dest=UserArt;
        if(path==null){if(File.Exists(dest))File.Delete(dest);return;}
        var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(LoadArt(path)));
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        var tmp=dest+"."+Guid.NewGuid().ToString("N");
        try{
            using(var f=File.Create(tmp))enc.Save(f);
            if(File.Exists(dest))File.Replace(tmp,dest,null);else File.Move(tmp,dest);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static T At<T>(Canvas parent,T element,double x,double y,double width,double height) where T:FrameworkElement {
        Canvas.SetLeft(element,x);Canvas.SetTop(element,y);element.Width=width;element.Height=height;
        parent.Children.Add(element);return element;
    }
    static TextBlock LabelAt(Canvas panel,string value,double x,double y,double width,double size,string ink=Paper,bool bold=false){
        return At(panel,new TextBlock{Text=value,FontSize=size,Foreground=Color(ink),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,
            TextTrimming=TextTrimming.CharacterEllipsis},x,y,width,Math.Ceiling(size*1.52));
    }
    static Border Box(Canvas p,double x,double y,double w,double h,string fill,string border=null,int radius=8){
        return At(p,new Border{Background=Color(fill),BorderBrush=border==null?null:Color(border),BorderThickness=new Thickness(border==null?0:1),
            CornerRadius=new CornerRadius(radius)},x,y,w,h);
    }
    static void SelectField(Canvas p,Option o,int x,int y,int width=446,int left=177){
        LabelAt(p,o.Caption,x,y+6,left-6,15);
        var items=new Style(typeof(ComboBoxItem));
        items.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(11,5,8,5)));
        items.Setters.Add(new Setter(Control.ForegroundProperty,Color(Paper)));
        var hi=new Trigger{Property=ComboBoxItem.IsHighlightedProperty,Value=true};
        hi.Setters.Add(new Setter(Control.ForegroundProperty,Color("14142A")));
        hi.Setters.Add(new Setter(Control.BackgroundProperty,Color(Accent)));items.Triggers.Add(hi);
        o.Combo=At(p,new ComboBox{ItemsSource=o.Names,SelectedIndex=0,FontSize=15,MaxDropDownHeight=280,
            Foreground=Color(Paper),Template=Choice,ItemContainerStyle=items},x+left,y,width-left,31);
        System.Windows.Automation.AutomationProperties.SetName(o.Combo,o.Caption);
    }

    static void BuildHome(Window window,bool test){
        var frame=new Canvas{Width=1080,Height=694,Background=Color("0B0C18")};
        var area=SystemParameters.WorkArea;
        double fit=Math.Min(1,Math.Min((area.Width-32)/1080,(area.Height-70)/694));
        window.SizeToContent=SizeToContent.WidthAndHeight;
        window.Content=new Viewbox{Child=frame,Width=1080*fit,Height=694*fit};
        window.Background=frame.Background;
        KeyboardNavigation.SetTabNavigation(frame,KeyboardNavigationMode.Cycle);
        Button Btn(Canvas c,string name,int x,int y,int width,int h,Action action,int size=15,string bg="292743",string ink=Paper,string edge=Edge){
            var b=At(c,new Button{Content=name,FontSize=size,FontWeight=FontWeights.SemiBold,
                Template=MenuButton,Background=Color(bg),Foreground=Color(ink),Cursor=Cursors.Hand,
                BorderBrush=Color(edge??"00000000"),BorderThickness=new Thickness(edge==null?0:1)},x,y,width,h);
            System.Windows.Automation.AutomationProperties.SetName(b,name);
            b.Click+=(s,e)=>{try{action();}catch(Exception ex){if(test)throw;MessageBox.Show(window,ex.Message,window.Title);}};
            return b;
        }
        Button Link(Canvas c,string name,int x,int y,int width,int h,Action action,int size=15,string ink=Paper)
            =>Btn(c,name,x,y,width,h,action,size,"00000000",ink,null);
        Box(frame,0,0,1080,73,"0F101E","141420",0);
        Box(frame,0,72,1080,1,"3A394E",null,0);
        for(int i=0;i<3;i++){
            var arrow=new System.Windows.Shapes.Path{Data=Geometry.Parse("M0,0 L10,0 21,15 10,30 0,30 11,15 Z"),
                Fill=Color(new[]{"E27A24","FFB62E","FFE199"}[i])};
            At(frame,arrow,31+i*14,22,22,30);
        }
        LabelAt(frame,"TC3",93,16,96,21,Paper,true).FontFamily=new FontFamily("Segoe UI Black");
        LabelAt(frame,"A R C A D E",93,45,95,11,Accent);
        var pages=Enumerable.Range(0,4).Select(i=>new Canvas{Width=1080,Height=560,Visibility=Visibility.Collapsed}).ToArray();
        var home=pages[0];var mode=pages[1];var options=pages[2];var help=pages[3];
        int current=0;
        var marker=Box(frame,0,70,94,3,Accent,null,0);
        var tabs=new Button[4];
        var names=new[]{"▷   Play","▤   Game mode","⚙   Settings","?   Help"};
        var widths=new[]{100,162,138,105};
        int pos=212;
        for(int i=0;i<4;i++){
            int n=i;
            tabs[n]=Link(frame,names[n],pos,8,widths[n],56,()=>ShowPage(n),15);
            pos+=widths[n];
        }
        Link(frame,"Quit    ×",963,8,90,56,()=>window.Close());
        foreach(var p in pages)At(frame,p,0,73,1080,560);
        void Pair(bool lan){OpenPair(window,false,null,lan);RefreshHome();}
        Box(home,32,22,1016,390,"0C2237",Edge,17);
        var imagePanel=At(home,new Grid{Clip=new RectangleGeometry(new Rect(0,0,1014,388),16,16)},33,23,1014,388);
        var artwork=new ImageBrush{Stretch=Stretch.UniformToFill};
        imagePanel.Children.Add(new Border{Width=660,HorizontalAlignment=HorizontalAlignment.Right,Background=artwork});
        var blend=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
        foreach(var pair in new[]{("22213D",0.0),("1B1A32",.351),("001B1A32",.402)})
            blend.GradientStops.Add(new GradientStop(((SolidColorBrush)Color(pair.Item1)).Color,pair.Item2));
        imagePanel.Children.Add(new Border{Background=blend});
        LabelAt(home,"LOCAL PLAY",61,51,260,12,Accent,true);
        LabelAt(home,"Time Crisis 3",59,69,338,33,Paper,true).FontFamily=new FontFamily("Segoe UI Black");
        var game=Btn(home,"Game mode",61,138,306,68,()=>ShowPage(1),15,"151429");
        var modeText=new Canvas{Width=304,Height=66};
        LabelAt(modeText,"▤",18,16,31,23,Accent);
        LabelAt(modeText,"GAME MODE",56,12,200,11,Muted);
        var solo=LabelAt(modeText,"",56,29,220,15,Paper,true);
        LabelAt(modeText,"›",277,14,24,24,Paper,true);game.Content=modeText;
        StartHint=LabelAt(home,"",61,218,332,14);
        StartHint.TextWrapping=TextWrapping.Wrap;StartHint.Height=48;StartHint.LineHeight=21;
        var play=Btn(home,"▷   Start solo",61,274,306,53,()=>{Launch(true);window.Close();},18,Accent,"0B0C18","FFE2A5");
        Btn(home,"Two players",61,337,148,44,()=>Pair(false));
        Btn(home,"LAN play",219,337,148,44,()=>Pair(true));
        void ReadArt(){
            artwork.ImageSource=null;
            foreach(string path in new[]{UserArt,Path.Combine(Root,"TC3 Artwork.png")}){
                if(path!=UserArt && Environment.GetEnvironmentVariable("SVEA_HIDE_DEFAULTS")=="1")break;
                try{if(File.Exists(path)){
                    artwork.Viewbox=path==UserArt?new Rect(0,0,1,1):new Rect(0,.154,1,.784);
                    artwork.ImageSource=LoadArt(path);break;
                }}catch(Exception){}
            }
            imagePanel.Visibility=artwork.ImageSource==null?Visibility.Collapsed:Visibility.Visible;
        }
        var pick=Link(home,"Choose launcher artwork",412,28,626,376,()=>{
            var d=new Microsoft.Win32.OpenFileDialog{Title="Choose launcher artwork",Filter="Pictures|*.png;*.jpg;*.jpeg;*.bmp"};
            if(d.ShowDialog(window)==true){SetArt(d.FileName);ReadArt();RefreshHome();}
        });
        var empty=new StackPanel();
        empty.Children.Add(new TextBlock{Text="Time Crisis 3",FontWeight=FontWeights.Bold,FontSize=34,Foreground=Color(Paper),HorizontalAlignment=HorizontalAlignment.Center});
        empty.Children.Add(new TextBlock{Text="Click to add your own image",TextDecorations=TextDecorations.Underline,Margin=new Thickness(0,14,0,0),Foreground=Color(Accent),FontSize=21,HorizontalAlignment=HorizontalAlignment.Center});
        pick.Content=empty;
        LabelAt(home,"Quick guide",32,435,270,20,Paper,true);
        Btn(home,"Artwork",370,431,132,32,()=>pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),14,"201F36","E1DEFF");
        Btn(home,"Reset art",512,431,132,32,()=>{SetArt(null);ReadArt();RefreshHome();},14,"201F36","E1DEFF");
        Link(home,"View controls    ↗",874,430,176,38,()=>{Mappings(window);RefreshHome();},15,Accent);
        var keyNames=new[]{"Credit","Start","Shoot","Pedal","Pause"};
        var keyX=new[]{32,214,411,659,912};
        var keyWidth=new[]{74,88,124,124,60};
        var chips=new TextBlock[5];
        for(int i=0;i<5;i++){
            var tile=Box(home,keyX[i],487,keyWidth[i],40,"20223B",Edge,6);
            chips[i]=new TextBlock{Foreground=Color(Paper),FontSize=14,FontWeight=FontWeights.SemiBold,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
            tile.Child=new Viewbox{StretchDirection=StretchDirection.DownOnly,Child=chips[i],Margin=new Thickness(4)};
            LabelAt(home,keyNames[i],keyX[i]+keyWidth[i]+12,497,86,14);
        }
        Box(frame,32,637,1016,1,"3D3C4B",null,0);
        var summary=LabelAt(frame,"",32,654,350,13,Muted);
        var updates=Link(frame,"Check for updates",393,644,294,40,()=>{
            var app=Path.Combine(Root,"TC3 Updates.exe");
            Process.Start(new ProcessStartInfo(app){UseShellExecute=false,WorkingDirectory=Root});window.Close();
        },14);
        var updater=Path.Combine(Root,"TC3 Updates.exe");
        updates.IsEnabled=File.Exists(updater);
        var version=Path.Combine(Root,"version.txt");
        if(File.Exists(version))updates.ToolTip="Time Crisis 3   /   v"+File.ReadAllText(version).Trim();
        if(!test && updates.IsEnabled && Environment.GetEnvironmentVariable("VPN3_HIDDEN_PROBE")==null)
            window.ContentRendered+=async(s,e)=>{
                try{
                    using(var child=Process.Start(new ProcessStartInfo(updater,"--check"){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Root})){
                        await System.Threading.Tasks.Task.Run(()=>child.WaitForExit());
                        if(child.ExitCode==10)updates.Content="Update available";
                    }
                }catch{}
            };
        LabelAt(frame,"TIME CRISIS 3     /     ARCADE",794,654,254,13,Muted).TextAlignment=TextAlignment.Right;


        void Head(Canvas panel,string title,string hint){
            LabelAt(panel,title,32,18,560,29,Paper,true);
            LabelAt(panel,hint,33,65,980,15,Muted);
        }
        void SaveHome(){
            Save(FileName);ShowPage(0);
        }
        Head(mode,"Game mode","Select a board and chapter for this session. In LAN play, the host selects the chapter.");
        Box(mode,32,110,495,345,"151529","34344D",14);
        Box(mode,552,110,496,345,"151529","34344D",14);
        LabelAt(mode,"SOLO PLAY",56,133,416,13,Accent,true);
        SelectField(mode,Options[0],56,174,447,159);
        SelectField(mode,Chapter,56,227,447,159);
        SelectField(mode,Startup,56,280,447,159);
        Startup.Combo.ToolTip="Hold Shift at startup to open this menu.";
        SoloP2=At(mode,new CheckBox{Content="Play as P2 in solo",FontSize=16,Foreground=Color(Paper),VerticalContentAlignment=VerticalAlignment.Center,
            ToolTip="Play on the right cabinet with your solo controls and profile."},56,331,427,30);
        Btn(mode,"Arcade settings",56,383,214,44,()=>{Arcade(window);RefreshHome();});
        Btn(mode,"Profiles",285,383,218,44,()=>Profiles(window));
        LabelAt(mode,"LINK PLAY",578,133,400,13,Accent,true);
        LabelAt(mode,"Two players on this PC",578,174,444,20,Paper,true);
        LabelAt(mode,"Choose controllers and split-screen layout.",578,210,444,15,Muted);
        Btn(mode,"Set up local co-op",578,246,444,43,()=>Pair(false));
        LabelAt(mode,"LAN play on two PCs",578,317,444,20,Paper,true);
        LabelAt(mode,"Use the same board and build on both PCs.",578,350,444,15,Muted);
        Btn(mode,"Host or join LAN",578,383,444,44,()=>Pair(true));
        Btn(mode,"Back",32,486,126,45,()=>ShowPage(0));
        Btn(mode,"Save settings",828,486,220,45,SaveHome,16,Accent,"0B0C18");
        Head(options,"Settings","Use Game mode to choose a board, chapter or player. Open Bindings to assign buttons and keys.");
        for(int i=0;i<2;i++){
            int x=32+i*520;
            Box(options,x,99,496,385,"151529","34344D",14);
            LabelAt(options,i==0?"DISPLAY  /  SOUND":"IMAGE  /  CONTROLS",x+22,110,450,13,Accent,true);
            for(int j=0;j<10;j++)SelectField(options,Options[1+i*10+j],x+22,136+34*j,451,178);
        }
        Btn(options,"Defaults",32,500,118,43,()=>{
            Chapter.Set("");SoloP2.IsChecked=false;Bezel="";SightFiles=new[]{"",""};HideSights=false;
            DefaultsForBoards();foreach(var o in All)o.Set("");RefreshHome();
        });
        Btn(options,"Performance",162,500,141,43,()=>{
            foreach(var o in Options){
                if(o.Key=="VPN3_RESOLUTION")o.Set("original");
                if(o.Key=="VPN3_SHOW_FPS")o.Set("1");
                if(new[]{"VPN3_CRT","VPN3_SHARPNESS","VPN3_AA","VPN3_AF"}.Contains(o.Key))o.Set("");
            }
            RefreshHome();
        });
        Btn(options,"Bindings",315,500,129,43,()=>{Mappings(window);RefreshHome();});
        Btn(options,"Profiles",456,500,114,43,()=>Profiles(window));
        Btn(options,"Arcade",582,500,113,43,()=>{Arcade(window);RefreshHome();});
        Btn(options,"Save & close",707,500,153,43,()=>{Save(FileName);window.Close();});
        Btn(options,"Save settings",872,500,176,43,SaveHome,16,Accent,"0B0C18");
        Head(help,"Quick guide","Open View controls to change your key bindings, mouse buttons and sights.");
        var tips=new[]{
            new[]{"Start a game","Use the credit and start buttons shown on Play. Shoot Solo Play or Link Play on the title screen."},
            new[]{"Shoot and reload","Hold the pedal to stand and shoot. Release it to take cover and reload. Shoot in cover to change weapon."},
            new[]{"Choose a chapter","Open Game mode to choose a starting area. The choice lasts for one session. Direct Start keeps the intro."},
            new[]{"During play","Esc opens Input Test and pause options. F11 toggles fullscreen. F10 arranges both local co-op windows."},
            new[]{"Skip Direct Start","Hold Shift when opening the launcher to return to this menu."}
        };
        for(int i=0;i<tips.Length;i++){
            int y=105+i*74;
            Box(help,32,y,1016,65,"151529","34344D",10);
            LabelAt(help,tips[i][0],52,y+18,208,17,Accent,true);
            var line=LabelAt(help,tips[i][1],267,y+21,755,15);
            line.TextWrapping=TextWrapping.Wrap;line.Height=43;
        }
        Btn(help,"Back",32,495,150,45,()=>ShowPage(0));
        Btn(help,"View controls",820,495,228,45,()=>{Mappings(window);RefreshHome();},16,Accent,"0B0C18");
        string Selected(Option o)=>o.Names[o.Combo.SelectedIndex];
        RefreshHome=()=>{
            solo.Text="Solo  /  Player "+(SoloP2.IsChecked==true?"2":"1")+(Chapter.Value=="0"?"":"   ·   "+Selected(Chapter).Replace("  "," "));
            game.ToolTip=Selected(Options[0])+"   /   "+Selected(Chapter);
            var bank=Banks[Options[13].Value=="K"?1:0];
            string KeyName(int index)=>Selected(bank[index]).Replace("Left mouse","Left click").Replace("Right mouse","Right click");
            chips[0].Text=KeyName(2);chips[1].Text=KeyName(3);chips[2].Text=KeyName(0);chips[3].Text=KeyName(1);chips[4].Text="Esc";
            StartHint.Text=(Rule[0]=='1'?"Free Play. Press "+KeyName(3)+" to start.":"Insert two credits, then press "+KeyName(3)+".")+"\nSelect Solo Play at the title screen.";
            summary.Text=Selected(Options[1])+"    /    "+Options[0].Value+"    /    "+(Rule[0]=='1'?"Free Play":"Coin Play");
            pick.Visibility=artwork.ImageSource==null?Visibility.Visible:Visibility.Collapsed;
        };
        ReadArt();
        foreach(var o in Options.Concat(new[]{Chapter}))
            o.Combo.SelectionChanged+=(s,e)=>RefreshHome();
        SoloP2.Checked+=(s,e)=>RefreshHome();SoloP2.Unchecked+=(s,e)=>RefreshHome();
        ShowPage=index=>{
            current=index;
            for(int i=0;i<4;i++){
                tabs[i].Foreground=Color(i==index?Accent:Paper);
                pages[i].Visibility=i==index?Visibility.Visible:Visibility.Collapsed;
            }
            Canvas.SetLeft(marker,Canvas.GetLeft(tabs[index])+5);marker.Width=widths[index]-10;
            RefreshHome();
            if(window.IsVisible)(index==0?play:tabs[index]).Focus();
        };
        ShowPage(0);
        window.Loaded+=(s,e)=>{if(current==0)play.Focus();else tabs[current].Focus();};
        window.PreviewKeyDown+=(s,e)=>{
            if(e.Key!=Key.Escape || Chapter.Combo.IsDropDownOpen || All.Any(o=>o.Combo.IsDropDownOpen))return;
            e.Handled=true;
            if(current!=0)ShowPage(0);else window.Close();
        };
    }
    static void CheckHome(Window win,string root){
        var view=(Viewbox)win.Content;
        int n=0;
        foreach(string name in new[]{"launcher","mode","settings","help"}){
            ShowPage(n++);
            var size=new Size(1080,694);
            view.Measure(size);view.Arrange(new Rect(size));view.UpdateLayout();
            var bmp=new RenderTargetBitmap(1080,694,96,96,PixelFormats.Pbgra32);
            bmp.Render(view.Child);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var f=File.Create(Path.Combine(root,name+".png")))enc.Save(f);
        }
        ShowPage(0);
    }
}

