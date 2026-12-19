using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Runtime.InteropServices;

internal static class PicoHeadsetOnly
{
    const string Signal=@"Local\PicoHeadsetOnly.Switch.v1";
    static readonly string Folder=Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData),"PicoHeadsetOnly");
    static readonly string Preference=Path.Combine(Folder,"resolution.txt");
    static readonly string[] Modes={"keep","1440p","4k"};
    static readonly bool Chinese=System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
    static string T(string en,string zh){return Chinese?zh:en;}
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

    static void Log(string text)
    {
        try{
            Directory.CreateDirectory(Folder);
            string path=Path.Combine(Folder,"switch.log");
            if(File.Exists(path)&&new FileInfo(path).Length>524288) File.WriteAllText(path,"");
            File.AppendAllText(path,DateTime.Now.ToString("s")+" "+text+Environment.NewLine);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static void Tell(string text)
    {
        MessageBox.Show(text,"PICO Headset Only",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    internal static string ReadMode()
    {
        if(!File.Exists(Preference))return "keep";
        string mode=File.ReadAllText(Preference).Trim().ToLowerInvariant();
        return Array.IndexOf(Modes,mode)<0 ? "keep" : mode;
    }
    internal static bool Choose4K(string mode,bool initial4k)
    {
        return mode=="4k" || (mode=="keep" && initial4k);
    }
    static void Settings()
    {
        Application.EnableVisualStyles();
        using(var f=new Form())
        {
            f.Text=T("PICO Headset Only","PICO 仅头显显示");
            f.StartPosition=FormStartPosition.CenterScreen;
            f.FormBorderStyle=FormBorderStyle.FixedDialog;
            f.MaximizeBox=false; f.MinimizeBox=false;
            f.AutoScaleMode=AutoScaleMode.Dpi;
            f.AutoScaleDimensions=new System.Drawing.SizeF(96,96);
            f.ClientSize=new System.Drawing.Size(460,246);
            f.Font=new System.Drawing.Font("Segoe UI",10);
            var title=new Label{Text=T("Resolution in headset-only mode","仅头显模式的目标分辨率"),Left=22,Top=20,Width=412,Height=27};
            var pick=new ComboBox{Left=22,Top=52,Width=414,DropDownStyle=ComboBoxStyle.DropDownList};
            pick.Items.AddRange(new object[]{T("Keep the virtual display resolution","沿用虚拟屏幕原有分辨率"),"2560 × 1440  (1440p)","3840 × 2160  (4K)"});
            pick.SelectedIndex=Array.IndexOf(Modes,ReadMode());
            var hint=new Label{Left=22,Top=96,Width=414,Height=84,Text=T(
                "Applies next time you switch. Start with a 1440p virtual display. For 4K, the tool waits for the stream to resume before requesting the higher resolution.",
                "下次切换时生效。建议先在头显中添加一块 1440p 虚拟屏幕。选择 4K 时，工具会等串流恢复后再提高分辨率。")};
            var save=new Button{Text=T("Save","保存"),Left=246,Top=189,Width=90,Height=34};
            var cancel=new Button{Text=T("Cancel","取消"),Left=346,Top=189,Width=90,Height=34,DialogResult=DialogResult.Cancel};
            save.Click+=delegate{
                try{
                    Directory.CreateDirectory(Folder);
                    File.WriteAllText(Preference,Modes[pick.SelectedIndex]);
                    f.DialogResult=DialogResult.OK;
                }catch(Exception e){Tell(e.Message);}
            };
            f.Controls.AddRange(new Control[]{title,pick,hint,save,cancel});
            f.AcceptButton=save;f.CancelButton=cancel;f.ShowDialog();
        }
    }

    static bool Abort(EventWaitHandle stop)
    {
        if(stop.WaitOne(250)){Log("restore requested");return true;}
        if(!StreamWatch.Usb()){Log("USB removed");return true;}
        if(GetAsyncKeyState(17)<0 && GetAsyncKeyState(18)<0 && GetAsyncKeyState(120)<0){
            Log("emergency key");return true;
        }
        return false;
    }
    static void Guard(int parent)
    {
        try{
            using(var p=Process.GetProcessById(parent)){
                if(p.ProcessName!=Process.GetCurrentProcess().ProcessName)return;
                p.WaitForExit();
            }
        }catch(ArgumentException){}
        Thread.Sleep(1200);
        EventWaitHandle current;
        if(EventWaitHandle.TryOpenExisting(Signal,out current)){current.Dispose();return;}
        Layout.Recover();
    }
    static void Restore(Layout old)
    {
        for(int i=0;i<4;i++){
            try{
                var cur=new Layout();
                bool usb=StreamWatch.Usb();
                if(cur.HasPanel && (!usb||cur.Summary==old.Summary||!cur.Pair))return;
                if(!cur.OnlyPico && !cur.Pair){Log("new display layout, left unchanged");return;}
                int rc=usb && i==0 && cur.SamePico(old) ? old.Both(false) : old.Single(false,false);
                Log("restore rc="+rc);
                Thread.Sleep(600);
                var now=new Layout();
                if(now.HasPanel){Log("restored"+now.Summary);return;}
            }catch(Exception e){Log("retry "+e.GetType().Name);}
            Thread.Sleep(400);
        }
        Layout.Recover();
    }
    static string Check(Layout layout)
    {
        if(!layout.Pair)return T("Keep the laptop panel and one extended PICO virtual display. Disconnect other monitors.",
            "请只保留笔记本内屏和一块 PICO 虚拟扩展屏，断开其他显示器。");
        if(!layout.IsQhd && !layout.Is4K)return T("Set the virtual display to 1440p or 4K.","请将虚拟屏幕设为 1440p 或 4K。");
        if(!StreamWatch.Usb())return T("Connect Space Pro by USB.","请通过 USB 连接 Space Pro。");
        if(!new StreamWatch(DateTime.MinValue).Live())return T("Start desktop streaming in PICO Connect. No recent render marker was found.",
            "请在 PICO 互联中开始桌面串流。未找到近期画面记录。");
        if(layout.Single(true,true)!=0 || layout.Single(false,true)!=0 || layout.Both(true)!=0 || layout.Promote(true)!=0 ||
            (layout.Is4K && layout.LowerVirtual(true)!=0))
            return T("Windows could not validate the switch. Start at 1440p.","Windows 无法验证切换配置，请先设置为 1440p。");
        return null;
    }
    static void Run(Layout old,EventWaitHandle stop,bool trial)
    {
        bool pending=Choose4K(ReadMode(),old.Is4K);
        Log("starting"+old.Summary+" target4K="+pending+" trial="+trial);
        var guard=new ProcessStartInfo(Application.ExecutablePath,"guard "+Process.GetCurrentProcess().Id);
        guard.UseShellExecute=false;
        guard.CreateNoWindow=true;
        guard.WindowStyle=ProcessWindowStyle.Hidden;
        using(var child=Process.Start(guard)){if(child==null)return;}
        SetThreadExecutionState(0x80000001);
        try{
            if(old.Is4K){
                if(old.LowerVirtual(false)!=0)throw new InvalidOperationException(
                    T("Start at 1440p and try again.","请先在头显中设为 1440p 再试。"));
                for(int i=0;i<14;i++)if(Abort(stop))return;
            }
            var pair=new Layout();
            if(!pair.Pair || !pair.SamePico(old) || !pair.IsQhd || pair.Single(true,true)!=0)
                throw new InvalidOperationException(T("The virtual display must be at 1440p for the switch.",
                    "切换时虚拟屏幕需要处于 1440p。"));
            if(!pair.IsPrimary){
                if(pair.Promote(true)!=0 || pair.Promote(false)!=0)
                    throw new InvalidOperationException(T("Could not select PICO as primary.","无法将 PICO 设为主显示器。"));
                Log("PICO primary, panel still on");
                var settle=new StreamWatch(DateTime.Now);
                for(int i=0;i<54;i++){
                    if(Abort(stop))return;
                    if(i>=16 && settle.Live())break;
                    if(i==53){Log("no render after promotion");return;}
                }
                pair=new Layout();
                Log("primary check"+pair.Summary);
                if(!pair.Pair || !pair.SamePico(old) || !pair.IsPrimary || !pair.IsQhd || pair.Single(true,true)!=0)return;
            }
            if(Abort(stop))return;
            var watch=new StreamWatch(DateTime.Now);
            int rc=pair.Single(true,false);
            if(rc!=0)throw new InvalidOperationException(T("Display switch failed. ","显示切换失败。")+rc);
            Stopwatch sw=Stopwatch.StartNew();
            long seen=0,next=0;
            string logged="";
            while(!Abort(stop)){
                long now=sw.ElapsedMilliseconds;
                if(trial && now>=30000){Log("trial complete");break;}
                if(now<next)continue;
                next=now+(pending?500:1000);
                var active=new Layout();
                if(logged!=active.Summary){logged=active.Summary;Log("active"+logged);}
                if(!active.OnlyPico || !active.SamePico(old)){Log("layout changed");break;}
                if(watch.Live()){
                    seen=now;
                    if(pending && watch.Upgrade(now) && active.IsQhd){
                        pending=false;
                        int upgrade=old.Single(true,true,!old.Is4K);
                        if(upgrade==0)upgrade=old.Single(true,false,!old.Is4K);
                        Log("4K request ms="+now+" markers="+watch.Fresh+" rc="+upgrade);
                    }
                }
                if(StreamWatch.Lost(now,seen)){Log("stream lost");break;}
            }
        }finally{
            try{Restore(old);}finally{SetThreadExecutionState(0x80000000);}
        }
    }

    [STAThread] static int Main(string[] args)
    {
        string cmd=args.Length==0?"toggle":args[0];
        try{
            if(cmd=="settings"){Settings();return 0;}
            if(cmd=="guard" && args.Length==2){Guard(int.Parse(args[1]));return 0;}
            if(cmd=="check" || cmd=="probe"){
                var layout=new Layout();
                string result=Check(layout)??T("Ready for a trial.","可以开始测试。");
                string message=layout.Summary+Environment.NewLine+ReadMode()+Environment.NewLine+result;
                Log(message);
                if(cmd=="check")Tell(message);
                return 0;
            }
            if(cmd!="off" && cmd!="toggle" && cmd!="test")return 2;
            bool fresh;
            using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Signal,out fresh)){
                if(!fresh){stop.Set();return 0;}
                if(cmd=="off"){Layout.Recover();return 0;}
                var layout=new Layout();
                string problem=Check(layout);
                if(problem!=null){Tell(problem);return 1;}
                Run(layout,stop,cmd=="test");
            }
            return 0;
        }catch(Exception e){
            Log("error "+e.GetType().Name);
            if(cmd!="guard" && cmd!="probe")Tell(e.Message);
            return 1;
        }
    }
}
