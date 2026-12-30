using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Runtime.InteropServices;
using System.Net;
using System.Net.Sockets;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Text;
using System.Collections.Generic;

// One map per PC. The prefix also holds TC4's seat registration, pause
// flags and two independent Raw Input streams. Never forward physical input.
sealed class CabinetPair : IDisposable {
    public readonly string Name=@"Local\TC4-"+Guid.NewGuid().ToString("N");
    const int Offset=279040, Size=2048, Payload=3*492, Port=24630;
    readonly MemoryMappedFile file;
    readonly MemoryMappedViewAccessor map;
    readonly EventWaitHandle[] ready;
    readonly Process[] games=new Process[2];
    readonly StreamWriter[] logs=new StreamWriter[2];
    static int Slot(int role,int n=0)=>Offset+Size*(2*role+(n&1));
    static int Pause(int role)=>139280*role+8;
    public CabinetPair(){
        file=MemoryMappedFile.CreateNew(Name,Offset+Size*4);
        map=file.CreateViewAccessor();
        ready=new[]{new EventWaitHandle(false,EventResetMode.AutoReset,Name+"-tc3a"),
                     new EventWaitHandle(false,EventResetMode.AutoReset,Name+"-tc3b")};
    }
    void Stop(int role){
        map.Write(Slot(role)+8,1);
        ready[role].Set();
    }
    void Start(int role,ProcessStartInfo run){
        run.EnvironmentVariables["TC4_LINK_ID"]=Name;
        run.EnvironmentVariables["TC4_LINK_SIDE"]=(role+1).ToString();
        run.EnvironmentVariables["TC3_LINK"]="1";
        run.CreateNoWindow=true;
        var p=new Process{StartInfo=run};
        if(run.EnvironmentVariables.ContainsKey("VPN3_HIDDEN_PROBE")){
            string dir=run.EnvironmentVariables["VPN3_CAPTURE_DIR"];
            if(String.IsNullOrEmpty(dir))throw new InvalidOperationException();
            var log=logs[role]=new StreamWriter(Path.Combine(dir,"test.log"),false){AutoFlush=true};
            log.WriteLine("[controls] P{0} input={1}",role+1,run.EnvironmentVariables["TC4_LINK_INPUT"]??"auto");
            run.RedirectStandardError=true;
            run.RedirectStandardOutput=true;
            DataReceivedEventHandler write=(s,e)=>{if(e.Data!=null)lock(log)log.WriteLine(e.Data);};
            p.ErrorDataReceived+=write;
            p.OutputDataReceived+=write;
        }
        p.Start();
        games[role]=p;
        if(logs[role]!=null){p.BeginErrorReadLine();p.BeginOutputReadLine();}
    }
    public void Dispose(){
        Stop(0);Stop(1);
        foreach(var p in games)if(p!=null){
            try{
                if(!p.WaitForExit(6000)){p.Kill();p.WaitForExit();}
                p.WaitForExit();
            }finally{p.Dispose();}
        }
        foreach(var log in logs)log?.Dispose();
        foreach(var e in ready)e.Dispose();
        map.Dispose();file.Dispose();
    }
    // The renderer sizes each half on its own monitor. As in TC4, keep
    // both halves above the taskbar only while a game has focus.
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr window,int index);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int w,int h,uint flags);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr window);
    internal static int MouseSeat(string first,string second)=>first=="m"?0:second=="m"?1:-1;
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    bool arrangeHeld;
    static System.Drawing.Rectangle Half(System.Drawing.Rectangle area,int seat){
        int mid=area.Left+area.Width/2;
        return System.Drawing.Rectangle.FromLTRB(seat==0?area.Left:mid,area.Top,seat==0?mid:area.Right,area.Bottom);
    }
    internal static bool TestArrange(){
        foreach(int width in new[]{1920,2561,3440}){
            var box=new System.Drawing.Rectangle(-width,-180,width,1080);
            var a=Half(box,0);var b=Half(box,1);
            if(a.Right!=b.Left||a.Width!=width/2||System.Drawing.Rectangle.Union(a,b)!=box)return false;
        }
        return true;
    }
    void LocalFocus(bool split,ref int mouse){
        var left=games[0].MainWindowHandle;
        var right=games[1].MainWindowHandle;
        if(left==IntPtr.Zero || right==IntPtr.Zero)return;
        var focus=GetForegroundWindow();
        bool active=focus==left || focus==right;
        // The pad accepts input when either game is active. The desktop
        // mouse needs its own window. Never steal focus after Alt+Tab.
        if(mouse>=0){
            var target=mouse==0?left:right;
            if(active && focus!=target)SetForegroundWindow(target);
            mouse=-1;
        }
        bool pressed=active && GetAsyncKeyState(0x79)<0;
        if(pressed&&!arrangeHeld){
            var screen=System.Windows.Forms.Screen.FromHandle(focus);
            var area=split?screen.Bounds:screen.WorkingArea;
            for(int i=0;i<2;i++){
                var rect=Half(area,i);
                SetWindowPos(i==0?left:right,IntPtr.Zero,rect.X,rect.Y,rect.Width,rect.Height,0x14);
            }
        }
        arrangeHeld=pressed;
        if(!split)return;
        foreach(var window in new[]{left,right}){
            bool top=(GetWindowLongW(window,-20)&8)!=0;
            if(top!=active)SetWindowPos(window,new IntPtr(active?-1:-2),0,0,0,0,0x4013);
        }
    }
    public int Local(ProcessStartInfo a,ProcessStartInfo b){
        Start(0,a);Start(1,b);
        bool hidden=a.EnvironmentVariables.ContainsKey("VPN3_HIDDEN_PROBE");
        bool split=!hidden && a.EnvironmentVariables.ContainsKey("TC4_SPLIT_SCREEN");
        int mouse=hidden?-1:MouseSeat(a.EnvironmentVariables["TC4_LINK_INPUT"],b.EnvironmentVariables["TC4_LINK_INPUT"]);
        while(!games[0].HasExited&&!games[1].HasExited){
            if(!hidden)LocalFocus(split,ref mouse);
            Thread.Sleep(50);
        }
        Stop(games[0].HasExited?0:1);
        foreach(var p in games)if(!p.WaitForExit(8000))return 70;
        return games[0].ExitCode!=0?games[0].ExitCode:games[1].ExitCode;
    }
    static byte[] RandomBytes(int n){
        var b=new byte[n];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);return b;
    }
    public static string NewCode()=>BitConverter.ToString(RandomBytes(6)).Replace("-","");
    public static bool Private(IPAddress ip){
        if(ip==null||ip.AddressFamily!=AddressFamily.InterNetwork)return false;
        var b=ip.GetAddressBytes();
        return b[0]==10 || (b[0]==172 && b[1]>=16 && b[1]<=31) ||
               (b[0]==192 && b[1]==168) || (b[0]==169 && b[1]==254) || IPAddress.IsLoopback(ip);
    }
    public static TcpClient Open(bool host,IPAddress ip,CancellationToken cancel){
        if(!Private(ip))throw new IOException("Enter the host's local IPv4 address.");
        if(host){
            var listener=new TcpListener(ip,Port);
            listener.ExclusiveAddressUse=true;
            listener.Start(1);
            try{
                var timer=Stopwatch.StartNew();
                while(timer.Elapsed.TotalSeconds<120){
                    cancel.ThrowIfCancellationRequested();
                    if(listener.Pending()){
                        var c=listener.AcceptTcpClient();
                        if(Private(((IPEndPoint)c.Client.RemoteEndPoint).Address))return c;
                        c.Dispose();
                    }else Thread.Sleep(40);
                }
                throw new IOException("No second player connected within two minutes.");
            }finally{listener.Stop();}
        }
        var client=new TcpClient(AddressFamily.InterNetwork);
        try{
            var task=client.ConnectAsync(ip,Port);
            if(!task.Wait(8000,cancel))throw new IOException("Could not reach the host.");
            return client;
        }catch{client.Dispose();throw;}
    }
    static byte[] Read(Stream stream,int count){
        var data=new byte[count];
        for(int pos=0;pos<count;){
            int n=stream.Read(data,pos,count-pos);
            if(n<=0)throw new EndOfStreamException("The other cabinet disconnected.");
            pos+=n;
        }
        return data;
    }
    static void Check(byte[] expected,byte[] actual){
        int differs=0;
        for(int j=0;j<expected.Length;j++)differs|=expected[j]^actual[j];
        if(differs!=0)throw new InvalidDataException("Check the session code, game version and arcade board on both PCs.");
    }
    // Both sides prove knowledge of the one-session code, with fresh nonces.
    // Packets are authenticated, not encrypted. Intended for trusted LANs.
    public static byte[] Pair(TcpClient c,int role,string code,string card){
        if(code.Length!=12||code.Any(x=>!Uri.IsHexDigit(x)))throw new IOException("Enter the 12-character connection code.");
        c.NoDelay=true;c.ReceiveTimeout=6000;c.SendTimeout=3000;
        var stream=c.GetStream();
        var mine=RandomBytes(32);
        stream.Write(mine,0,mine.Length);
        var other=Read(stream,32);
        var label=Encoding.ASCII.GetBytes("TC3-IL-v3-"+card);
        var transcript=label.Concat(role==0?mine:other).Concat(role==0?other:mine).ToArray();
        using(var mac=new HMACSHA256(Encoding.ASCII.GetBytes(code.ToUpperInvariant()))){
            Func<int,byte[]> tag=i=>mac.ComputeHash(transcript.Concat(new[]{(byte)i}).ToArray());
            var proof=tag(role);
            stream.Write(proof,0,proof.Length);
            Check(tag(1-role),Read(stream,32));
            return tag(2);
        }
    }
    const int Header=16;
    static void Set(byte[] b,int at,int v)=>Buffer.BlockCopy(BitConverter.GetBytes(v),0,b,at,4);
    // Data frames and control frames share one ordered TCP stream per direction.
    void Receive(NetworkStream stream,int peer,byte[] key){
        using(var mac=new HMACSHA256(key)){
            int wanted=1,number=0;
            while(true){
                var b=Read(stream,Header+Payload+32);
                Check(mac.ComputeHash(b,0,Header+Payload),b.Skip(Header+Payload).ToArray());
                int kind=b[0],pause=b[1],valid=b[2],seq=BitConverter.ToInt32(b,4);
                if(b[3]!=peer || BitConverter.ToInt32(b,8)!=++number || pause>2 || kind>2 || valid>1)
                    throw new InvalidDataException("Invalid cabinet packet.");
                if(kind==2)break;
                // Ready, pause, input test, chapter request and acknowledgement.
                int state=b[12]==0?pause:b[12];
                if(state>4 && !(peer==1 && (state==5 || (state>=22 && state<=31))) &&
                   !(peer==0 && state>=12 && state<=21))throw new InvalidDataException("Unknown chapter state.");
                map.Write(Pause(peer),state);
                if(kind==0)continue;
                if(seq!=wanted++)throw new InvalidDataException("Cabinet sequence mismatch.");
                int slot=Slot(peer,seq);
                map.Write(slot+4,valid);
                if(valid==1)map.WriteArray(slot+16,b,Header,Payload);
                Thread.MemoryBarrier();
                map.Write(slot,seq);
                ready[peer].Set();
            }
        }
    }
    public int Lan(ProcessStartInfo run,int role,TcpClient c,byte[] key){
        var stream=c.GetStream();
        var peer=1-role;
        // Authenticate the host selection before either side starts its board.
        using(var mac=new HMACSHA256(key)){
            var selection=new byte[]{0x43,0x48,byte.Parse(run.EnvironmentVariables["TC3_CHAPTER"])}
                    .Concat(Encoding.ASCII.GetBytes(run.EnvironmentVariables["TC3_ARCADE"])).ToArray();
            if(role==0){
                var packet=selection.Concat(mac.ComputeHash(selection)).ToArray();
                stream.Write(packet,0,packet.Length);
            }else{
                selection=Read(stream,6);
                Check(mac.ComputeHash(selection),Read(stream,32));
                if(selection[0]!=0x43||selection[1]!=0x48||selection[2]>10)throw new InvalidDataException("Invalid chapter.");
                run.EnvironmentVariables["TC3_CHAPTER"]=selection[2].ToString();
                  var rule=Encoding.ASCII.GetString(selection,3,3);
                  if(!Tc3.ValidRule(rule))throw new InvalidDataException("Invalid arcade settings.");
                  run.EnvironmentVariables["TC3_ARCADE"]=rule;
            }
        }
        Start(role,run);
        var receiver=Task.Factory.StartNew(()=>Receive(stream,peer,key),TaskCreationOptions.LongRunning);
        try{
            using(var mac=new HMACSHA256(key)){
                var timer=Stopwatch.StartNew();
                int number=0,seq=1,last=-1;
                while(!receiver.IsCompleted){
                    int slot=Slot(role,seq);
                    bool end=map.ReadInt32(Slot(role)+8)!=0 || games[role].HasExited;
                    bool available=map.ReadInt32(slot)==seq;
                    int paused=Math.Max(1,map.ReadInt32(Pause(role)));
                    if(!available && !end && last==paused && timer.ElapsedMilliseconds<500){
                        ready[role].WaitOne(20);continue;
                    }
                    var b=new byte[Header+Payload+32];
                    b[0]=(byte)(end?2:available?1:0);
                    b[1]=(byte)Math.Min(2,paused);b[12]=(byte)(paused>2?paused:0);b[3]=(byte)role;
                    Set(b,8,++number);
                    if(available&&!end){
                        Thread.MemoryBarrier();
                        b[2]=(byte)map.ReadInt32(slot+4);
                        if(b[2]==1)map.ReadArray(slot+16,b,Header,Payload);
                        Set(b,4,seq++);
                    }
                    mac.ComputeHash(b,0,Header+Payload).CopyTo(b,Header+Payload);
                    stream.Write(b,0,b.Length);
                    last=paused;timer.Restart();
                    if(end)break;
                }
            }
            if(receiver.IsCompleted)receiver.GetAwaiter().GetResult();
        }finally{
            Stop(peer);
            c.Close();
            try{receiver.GetAwaiter().GetResult();}catch(IOException){}catch(ObjectDisposedException){}
        }
        if(!games[role].WaitForExit(8000))return 70;
        return games[role].ExitCode;
    }
}

