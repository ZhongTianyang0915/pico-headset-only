using System;
using System.IO;
using System.Globalization;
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
    static readonly string LanguagePreference=Path.Combine(Folder,"language.txt");
    static readonly string[] Modes={"keep","1440p","4k"};
    static string language=AppLanguage.Resolve("auto",CultureInfo.CurrentUICulture);
    internal static string T(string en,string simplified,string traditional)
    {
        return AppLanguage.Text(language,en,simplified,traditional);
    }
    static string Title()
    {
        return T("PICO Headset Only","PICO 仅头显显示","PICO 僅頭顯顯示");
    }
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
    static void Tell(string text,MessageBoxIcon icon=MessageBoxIcon.Information)
    {
        MessageBox.Show(text,Title(),MessageBoxButtons.OK,icon);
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
    static string ModeLabel(string mode)
    {
        if(mode=="1440p")return "2560 × 1440 (1440p)";
        if(mode=="4k")return "3840 × 2160 (4K)";
        return T("Keep the virtual display resolution","沿用虚拟屏幕原有分辨率","沿用虛擬螢幕原有解析度");
    }
    static void Settings()
    {
        Application.EnableVisualStyles();
        using(var f=new Form())
        {
            f.StartPosition=FormStartPosition.CenterScreen;
            f.FormBorderStyle=FormBorderStyle.FixedDialog;
            f.MaximizeBox=false; f.MinimizeBox=false;
            f.AutoScaleMode=AutoScaleMode.Dpi;
            f.AutoScaleDimensions=new System.Drawing.SizeF(96,96);
            f.ClientSize=new System.Drawing.Size(494,328);
            f.Font=new System.Drawing.Font("Segoe UI",10);
            var languageLabel=new Label{Left=22,Top=20,Width=450,Height=26};
            var languagePick=new ComboBox{Left=22,Top=48,Width=450,DropDownStyle=ComboBoxStyle.DropDownList};
            languagePick.Items.AddRange(new object[]{"Windows","English","简体中文","繁體中文"});
            string savedLanguage=AppLanguage.Read(LanguagePreference);
            languagePick.SelectedIndex=Array.IndexOf(AppLanguage.Choices,savedLanguage);
            var resolutionLabel=new Label{Left=22,Top=99,Width=450,Height=26};
            var resolutionPick=new ComboBox{Left=22,Top=126,Width=450,DropDownStyle=ComboBoxStyle.DropDownList};
            string savedMode=ReadMode();
            var hint=new Label{Left=22,Top=171,Width=450,Height=93};
            var save=new Button{Left=282,Top=273,Width=90,Height=34};
            var cancel=new Button{Left=382,Top=273,Width=90,Height=34,DialogResult=DialogResult.Cancel};
            string previousLanguage=language;
            Action refresh=delegate{
                language=AppLanguage.Resolve(AppLanguage.Choices[languagePick.SelectedIndex],CultureInfo.CurrentUICulture);
                f.Text=Title();
                languageLabel.Text=T("Interface language","界面语言","介面語言");
                resolutionLabel.Text=T("Resolution in headset-only mode","仅头显模式的目标分辨率","僅頭顯模式的目標解析度");
                int selected=resolutionPick.SelectedIndex;
                resolutionPick.Items.Clear();
                foreach(string mode in Modes)resolutionPick.Items.Add(ModeLabel(mode));
                resolutionPick.SelectedIndex=selected<0 ? Array.IndexOf(Modes,savedMode) : selected;
                hint.Text=T(
                    "The resolution applies the next time you switch. Start at 1440p in the headset. If you select 4K, the tool waits for streaming to resume before raising the resolution.",
                    "分辨率在下次切换时生效。建议先在头显中将虚拟屏幕设为 1440p。若选择 4K，工具会等串流恢复后再提高分辨率。",
                    "解析度會在下次切換時生效。建議先在頭戴裝置將虛擬螢幕設為 1440p。若選擇 4K，工具會等串流恢復後再提高解析度。");
                save.Text=T("Save","保存","儲存");
                cancel.Text=T("Cancel","取消","取消");
            };
            refresh();
            languagePick.SelectedIndexChanged+=delegate{if(languagePick.SelectedIndex>=0)refresh();};
            save.Click+=delegate{
                try{
                    string mode=Modes[resolutionPick.SelectedIndex];
                    string choice=AppLanguage.Choices[languagePick.SelectedIndex];
                    if(mode!=savedMode || choice!=savedLanguage)Directory.CreateDirectory(Folder);
                    if(mode!=savedMode)File.WriteAllText(Preference,mode);
                    if(choice!=savedLanguage)AppLanguage.Save(LanguagePreference,choice);
                    f.DialogResult=DialogResult.OK;
                }catch(Exception e){
                    Log("settings error "+e.GetType().Name);
                    Tell(T("Could not save settings.","无法保存设置。","無法儲存設定。")+Environment.NewLine+ErrorCode(e),
                        MessageBoxIcon.Error);
                }
            };
            f.Controls.AddRange(new Control[]{languageLabel,languagePick,resolutionLabel,resolutionPick,hint,save,cancel});
            f.AcceptButton=save;f.CancelButton=cancel;
            if(f.ShowDialog()!=DialogResult.OK)language=previousLanguage;
        }
    }

    static string ErrorCode(Exception e)
    {
        return e.GetType().Name+" (0x"+e.HResult.ToString("X8",CultureInfo.InvariantCulture)+")";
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
    static string Check(Layout layout,out string servicePath)
    {
        servicePath=null;
        if(!layout.Pair)return T("Keep the laptop panel and one extended PICO virtual display. Disconnect other monitors.",
            "请只保留笔记本内屏和一块 PICO 虚拟扩展屏，断开其他显示器。",
            "請只保留筆電內建螢幕和一個 PICO 虛擬延伸螢幕，並拔除其他螢幕。");
        if(layout.PanelIsQhd)return T(
                    "Both displays are at 1440p. Use a different laptop resolution so the PICO stream can be identified.",
                    "内屏和虚拟屏都是 1440p，无法区分两路视频。请先把内屏设成其他分辨率。",
                    "內建螢幕和虛擬螢幕都是 1440p，無法辨識兩路影像。請先將內建螢幕設為其他解析度。");
        if(!layout.IsQhd && !layout.Is4K)return T("Set the virtual display to 1440p or 4K.",
            "请将虚拟屏幕设为 1440p 或 4K。","請將虛擬螢幕設為 1440p 或 4K。");
        if(!StreamWatch.Usb())return T("Connect Space Pro by USB.","请通过 USB 连接 Space Pro。","請透過 USB 連接 Space Pro。");
        servicePath=StreamWatch.FindService();
        if(servicePath==null)return T(
            "No recent video records in either PICO Connect log location. Check desktop streaming and log access.",
            "未在两个 PICO 互联日志位置找到近期画面记录。请检查桌面串流及日志读取权限。",
            "在兩處 PICO 互聯記錄位置都找不到近期畫面。請檢查桌面串流和記錄檔讀取權限。");
        if(layout.Single(true,true)!=0 || layout.Single(false,true)!=0 || layout.Both(true)!=0 || layout.Promote(true)!=0 ||
            (layout.Is4K && layout.LowerVirtual(true)!=0))
            return T("Windows could not validate the switch. Start at 1440p.",
                "Windows 无法验证切换配置，请先设置为 1440p。",
                "Windows 無法驗證切換設定。請先將虛擬螢幕設為 1440p。");
        return null;
    }
    static void Run(Layout old,EventWaitHandle stop,bool trial,string servicePath)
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
                if(old.LowerVirtual(false)!=0)throw new UserFacingException(
                    T("Start at 1440p and try again.","请先在头显中设为 1440p 再试。","請先在頭戴裝置設為 1440p，再試一次。"));
                for(int i=0;i<14;i++)if(Abort(stop))return;
            }
            var pair=new Layout();
            if(!pair.Pair || !pair.SamePico(old) || !pair.IsQhd || pair.Single(true,true)!=0)
                throw new UserFacingException(T("The virtual display must be at 1440p for the switch.",
                    "切换时虚拟屏幕需要处于 1440p。","切換時虛擬螢幕必須設為 1440p。"));
            bool promoted=!pair.IsPrimary;
            if(promoted){
                if(pair.Promote(true)!=0 || pair.Promote(false)!=0)
                    throw new UserFacingException(T("Could not select PICO as primary.",
                        "无法将 PICO 设为主显示器。","無法將 PICO 設為主要螢幕。"));
                Log("PICO primary, panel still on");
            }
            var settle=new StreamWatch(DateTime.Now,servicePath);
            var wait=Stopwatch.StartNew();
            bool ready=false;
            while(wait.ElapsedMilliseconds<15000){
                if(Abort(stop))return;
                if(wait.ElapsedMilliseconds<(promoted?5000:1000))continue;
                if(!settle.ReadyToSwitch())continue;
                pair=new Layout();
                if(!pair.Pair || !pair.SamePico(old) || !pair.IsPrimary || !pair.IsQhd ||
                   pair.PanelIsQhd || pair.Single(true,true)!=0){
                    Log("startup blocked: display layout changed");
                    return;
                }
                ready=true;break;
            }
            if(!ready){
                Log("startup blocked: 1440p video unconfirmed, panel retained");
                throw new UserFacingException(T(
                    "PICO Connect did not confirm live video on the 1440p virtual display. The laptop screen was kept on. Reconnect the virtual display in the headset, check that its picture updates and try again.",
                    "未能确认 1440p 虚拟屏正在传送画面，已保留笔记本内屏。请在头显的 PICO 互联中重新连接虚拟屏，确认画面能更新后再试。",
                    "無法確認 1440p 虛擬螢幕正在傳送畫面，已保留筆電內建螢幕。請在頭戴裝置的 PICO 互聯中重新連接虛擬螢幕，確認畫面會更新後再試。"));
            }
            if(stop.WaitOne(0))return;
            Log("primary check: 1440p video confirmed ms="+wait.ElapsedMilliseconds+pair.Summary);
            var watch=new StreamWatch(DateTime.Now,servicePath);
            int rc=pair.Single(true,false);
            if(rc!=0)throw new UserFacingException(T("Display switch failed. ","显示切换失败。","螢幕切換失敗。")+rc);
            Stopwatch sw=Stopwatch.StartNew();
            long seen=0,next=0;
            string logged="";
            bool idleLogged=false;
            while(!Abort(stop)){
                long now=sw.ElapsedMilliseconds;
                if(trial && now>=30000){Log("trial complete");break;}
                if(now<next)continue;
                next=now+(pending?500:1000);
                var active=new Layout();
                if(logged!=active.Summary){logged=active.Summary;Log("active"+logged);}
                if(!active.OnlyPico || !active.SamePico(old)){Log("layout changed");break;}
                if(watch.Live()){
                    seen=now;idleLogged=false;
                    if(pending && watch.Upgrade(now) && active.IsQhd){
                        pending=false;
                        int upgrade=old.Single(true,true,!old.Is4K);
                        if(upgrade==0)upgrade=old.Single(true,false,!old.Is4K);
                        Log("4K request ms="+now+" markers="+watch.Fresh+" rc="+upgrade);
                    }
                }
                var checkAt=DateTime.Now;
                watch.PollDesktop(checkAt,active.Is4K?3840:active.IsQhd?2560:0,
                    active.Is4K?2160:active.IsQhd?1440:0);
                if(StreamWatch.Lost(now,seen) && !watch.IdleGrace(checkAt,now,seen)){
                    Log("stream lost after ms="+(now-seen));break;
                }else if(!idleLogged && now-seen>=30000 && seen>0){
                    Log("static desktop: live clock and desktop statistics");idleLogged=true;
                }
            }
        }finally{
            try{Restore(old);}finally{SetThreadExecutionState(0x80000000);}
        }
    }

    [STAThread] static int Main(string[] args)
    {
        string cmd=args.Length==0?"toggle":args[0];
        try{
            language=AppLanguage.Resolve(AppLanguage.Read(LanguagePreference),CultureInfo.CurrentUICulture);
            if(cmd=="settings"){Settings();return 0;}
            if(cmd=="guard" && args.Length==2){Guard(int.Parse(args[1]));return 0;}
            string servicePath;
            if(cmd=="check" || cmd=="probe"){
                var layout=new Layout();
                string result=Check(layout,out servicePath)??T("Ready for a trial.","可以开始测试。","可以開始測試。");
                string mode=ReadMode();
                Log(layout.Summary+Environment.NewLine+mode+Environment.NewLine+result);
                if(cmd=="check"){
                    string displays=layout.Summary
                        .Replace(" internal ",T(" Internal panel "," 内屏 "," 內建螢幕 "))
                        .Replace(" other ",T(" Other display "," 其他显示器 "," 其他螢幕 "))
                        .Replace(" unknown ",T(" Unknown display "," 未知显示器 "," 未知螢幕 "));
                    Tell(displays.TrimStart()+Environment.NewLine+ModeLabel(mode)+Environment.NewLine+result);
                }
                return 0;
            }
            if(cmd!="off" && cmd!="toggle" && cmd!="test")return 2;
            bool fresh;
            using(var stop=new EventWaitHandle(false,EventResetMode.ManualReset,Signal,out fresh)){
                if(!fresh){stop.Set();return 0;}
                if(cmd=="off"){Layout.Recover();return 0;}
                var layout=new Layout();
                string problem=Check(layout,out servicePath);
                if(problem!=null){Tell(problem);return 1;}
                Run(layout,stop,cmd=="test",servicePath);
            }
            return 0;
        }catch(Exception e){
            Log("error "+e.GetType().Name);
            if(cmd!="guard" && cmd!="probe"){
                var problem=e as UserFacingException;
                string message=problem!=null ? problem.Message :
                    T("PICO Headset Only encountered an error.","PICO 仅头显显示遇到错误。","PICO 僅頭顯顯示發生錯誤。")+
                    Environment.NewLine+ErrorCode(e);
                Tell(message,MessageBoxIcon.Error);
            }
            return 1;
        }
    }
}
