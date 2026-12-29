using System;
using System.Globalization;
using System.IO;

class Tests
{
    static int count;
    static void Assert(bool pass, string test)
    {
        if(!pass)throw new Exception(test);
        count++;
    }

    static void TestLanguage()
    {
        var en=CultureInfo.GetCultureInfo("en-US");
        var simplified=CultureInfo.GetCultureInfo("zh-CN");
        foreach(string name in new[]{"zh-TW","zh-HK","zh-MO","zh-Hant"})
            Assert(AppLanguage.Resolve("auto",CultureInfo.GetCultureInfo(name))=="zh-Hant","traditional Windows language "+name);
        foreach(string name in new[]{"zh-CN","zh-SG","zh-Hans","zh"})
            Assert(AppLanguage.Resolve("auto",CultureInfo.GetCultureInfo(name))=="zh-Hans","simplified Windows language "+name);
        Assert(AppLanguage.Resolve("",CultureInfo.GetCultureInfo("ja-JP"))=="en","unsupported Windows language");
        Assert(AppLanguage.Resolve("invalid",simplified)=="zh-Hans","invalid override uses Windows language");
        Assert(AppLanguage.Resolve(" en ",simplified)=="en","manual English overrides Windows language");
        Assert(AppLanguage.Resolve("zh-hant",en)=="zh-Hant","manual Traditional Chinese overrides Windows language");
        Assert(AppLanguage.Resolve("zh-Hans",en)=="zh-Hans","manual Simplified Chinese overrides Windows language");
        Assert(AppLanguage.Text("en","English","简体中文","繁體中文")=="English","English message");
        Assert(AppLanguage.Text("zh-Hans","English","简体中文","繁體中文")=="简体中文","Simplified Chinese message");
        Assert(AppLanguage.Text("zh-Hant","English","简体中文","繁體中文")=="繁體中文","Traditional Chinese message");

        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"language-test-"+Guid.NewGuid().ToString("N")+".txt");
        try{
            Assert(AppLanguage.Read(path)=="auto","first run follows Windows language");
            AppLanguage.Save(path,"zh-Hant");
            Assert(AppLanguage.Resolve(AppLanguage.Read(path),en)=="zh-Hant","manual language retained");
            AppLanguage.Save(path,"auto");
            Assert(AppLanguage.Resolve(AppLanguage.Read(path),simplified)=="zh-Hans","automatic setting replaces saved language");
        }finally{File.Delete(path);}
    }
    static void TestPromotion()
    {
        var origin=new DateTime(2026,1,1);
        var now=origin.AddSeconds(8);
        Func<int,string,string> eventAt=(ms,s)=>"["+origin.AddMilliseconds(ms).ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+"] "+s+"\n";
        const string frame="video_source_win.cpp:853 ProcessRenderTexture:";
        const string prefix="NotifyReceiveEvent: receive event UpdateDesktopStreamingStatisticsEvent, {";
        const string suffix="content_type: kStreamingContentDesktop}";
        const string panel="video_stream_stats { description: \"20\\000\" frame_rate: 90 width: 2880 height: 1800 } ";
        const string pico="video_stream_stats { description: \"31\\000\" frame_rate: 90 width: 2560 height: 1440 } ";
        Func<int,string,string> sample=(ms,s)=>eventAt(ms,prefix+s+suffix);
        string two=sample(6500,panel+pico)+sample(7500,pico+panel);
        var guard=new StreamWatch(origin);
        Assert(!guard.TargetReady(two,now),"startup requires recent render, not just stats");
        Assert(guard.Read(eventAt(7100,frame),now),"generic render marker present");
        Assert(guard.TargetReady(two,now),"stable QHD next to laptop at either index");
        Assert(guard.TargetReady(sample(6600,pico)+sample(7600,pico),now),"target-only QHD after promotion");
        Assert(!guard.TargetReady(sample(6700,panel)+sample(7700,panel),now),"active laptop cannot authorize panel shutdown");
        Assert(!guard.TargetReady(two+sample(7800,panel),now),"target gone while laptop is rendering");
        Assert(!guard.TargetReady(sample(7200,pico)+sample(7200,pico),now),"duplicate does not count twice");
        Assert(!guard.TargetReady(sample(7200,pico)+sample(7250,pico),now),"batched telemetry is not continuity");
        Assert(!guard.TargetReady(sample(6400,pico)+sample(7400,pico.Replace("31","32")),now),"different streams");
        Assert(!guard.TargetReady(sample(6400,pico+pico)+sample(7400,pico+pico),now),"ambiguous QHD");
        Assert(!guard.TargetReady(two.Replace("frame_rate: 90","frame_rate: 0"),now),"zero frame rate");
        Assert(!guard.TargetReady(two.Replace("kStreamingContentDesktop","other"),now),"not desktop video");
        Assert(!guard.TargetReady(two.Replace("2560","3840"),now),"wrong width");
        Assert(!guard.TargetReady(two.Replace("1440","2160"),now),"wrong height");
        Assert(!guard.TargetReady(sample(2000,pico)+sample(3000,pico),now),"stale samples");
        Assert(!guard.TargetReady(sample(8800,pico)+sample(9500,pico),now),"future samples");
        Assert(!guard.TargetReady(sample(-50,pico)+sample(7450,pico),now),"pre-switch observations excluded");
        Assert(!guard.TargetReady(two+sample(7700,pico.Replace("frame_rate: 90","frame_rate: 0")),now),"latest inactive target wins");
        var partialStop=new StreamWatch(origin);
        partialStop.Read(eventAt(7100,frame)+eventAt(7600,"StopDisplayStreaming: stop_all=0")+eventAt(7750,frame),now);
        Assert(!partialStop.TargetReady(two,now),"per-display stop invalidates earlier startup proof");
        var restarted=new StreamWatch(origin);
        restarted.Read(eventAt(6550,"StopDisplayStreaming: no video stream existed")+eventAt(6900,"StartDisplayStreaming: {{display_id:")+eventAt(7100,frame),now);
        Assert(!restarted.TargetReady(two,now),"both samples must follow the most recent stream start");
        Assert(restarted.TargetReady(sample(7000,pico)+sample(7800,pico),now),"post-restart target is stable");
        Assert(!guard.TargetReady(two,now.AddSeconds(8)),"old frame invalid");
        Assert(!guard.TargetReady(sample(6600,pico)+sample(7600,pico)+"[partial data",now.AddSeconds(5)),"no partial stale acceptance");
    }

    static void TestServiceLogs()
    {
        var origin=new DateTime(2026,1,1);
        var now=origin.AddSeconds(40);
        Func<int,string,string> at=(s,text)=>"["+origin.AddSeconds(s).ToString("yyyy-MM-dd HH:mm:ss.fff",CultureInfo.InvariantCulture)+"] "+text+"\n";
        const string frame="video_source_win.cpp:853 ProcessRenderTexture:";
        const string start="StartDisplayStreaming: {{display_id:";
        const string stop="StopDisplayStreaming: stop_all=1";
        const string sync="clock_synchronization.cpp:444 ClockSync updated,";
        string folder=Path.Combine(Path.GetTempPath(),"pico-log-test-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        string common=Path.Combine(folder,"common.log"),user=Path.Combine(folder,"user.log");
        Func<string> choose=()=>StreamWatch.FindService(common,user,now);
        try{
            Assert(choose()==null,"missing logs cannot enable a switch");
            File.WriteAllText(user,at(1,frame));
            File.WriteAllText(common,at(38,frame)+at(39,frame));
            File.SetLastWriteTime(common,origin.AddDays(-2));
            Assert(choose()==common,"live shared log with stale user log and stale file time");
            File.WriteAllText(user,at(38,frame));
            Assert(choose()==common,"prefer live common log when both are present");
            File.WriteAllText(common,at(2,frame));
            Assert(choose()==user,"ignore old shared log on a user installation");
            File.Delete(common);
            Assert(choose()==user,"legacy user log only");
            File.WriteAllText(common,"");
            Assert(choose()==user,"empty log does not mask a live legacy installation");
            File.WriteAllText(common,at(51,frame)+"not a timestamp\n");
            Assert(choose()==user,"ignore invalid timestamps");
            File.WriteAllText(common,at(35,start)+at(36,frame)+at(38,stop));
            File.WriteAllText(user,at(38,start)+at(39,frame));
            Assert(choose()==null,"stopped common session cannot borrow a user stream");
            File.AppendAllText(common,at(39,frame));
            Assert(choose()==null,"stale user start cannot revive a stopped stream");
            File.AppendAllText(common,at(39,start)+at(40,frame));
            Assert(choose()==common,"new start on the same source");
            File.WriteAllText(common,at(38,sync));
            Assert(choose()==null,"clock alone cannot authorize a conflicting source");
            File.WriteAllText(common,at(39,frame).TrimEnd());
            File.WriteAllText(user,at(2,frame));
            Assert(choose()==null,"partial marker waits for its newline");
            File.AppendAllText(common,"\n");
            Assert(choose()==common,"complete marker accepted");
            var fixedSource=new StreamWatch(now,common);
            Assert(!fixedSource.LiveAt(now),"new phase cannot reuse an earlier frame");
            File.WriteAllText(common,at(41,start)+at(42,frame));
            File.WriteAllText(user,at(43,stop));
            Assert(fixedSource.LiveAt(origin.AddSeconds(43)) && fixedSource.Fresh==1,"other path cannot stop a bound stream");
            Assert(fixedSource.LiveAt(origin.AddSeconds(43)) && fixedSource.Fresh==1,"no duplicate on reread");
            File.Delete(common);
            File.WriteAllText(user,at(51,start)+at(52,frame)+at(53,sync));
            Assert(!fixedSource.LiveAt(origin.AddSeconds(53)),"no fallback after selected file disappears");
            File.WriteAllText(common,at(54,frame));
            Assert(fixedSource.LiveAt(origin.AddSeconds(54)),"resume after rotation on same path");
            File.AppendAllText(common,at(55,stop)+at(56,frame));
            Assert(!fixedSource.LiveAt(origin.AddSeconds(56)) && fixedSource.Fresh==0,"explicit stop wins after rotation");
        }finally{
            File.Delete(common);File.Delete(user);Directory.Delete(folder);
        }
    }

    static void Main()
    {
        TestLanguage();
        TestPromotion();
        TestServiceLogs();
        foreach(string m in new[]{"keep","1440p","4k"})
            foreach(bool original in new[]{false,true})
                Assert(PicoHeadsetOnly.Choose4K(m,original)==(m=="keep"?original:m=="4k"),"mode "+m);
        foreach(int code in new[]{6,11,13,int.MinValue})
            Assert(Layout.Classify(code,"panel")=="internal","panel");
        Assert(Layout.Classify(5,"HDMI")=="other","external");
        Assert(Layout.Classify(16,"DISPLAY#BTD0001#example")=="PICO","virtual");
        Assert(Layout.Classify(16,"DISPLAY#other#example")=="other","unknown adapter");
        var t=new DateTime(2026,1,1,0,0,0);
        var w=new StreamWatch(t);
        const string frame="video_source_win.cpp ProcessRenderTexture:";
        const string start="StartDisplayStreaming: {{display_id:";
        const string stop="StopDisplayStreaming: no video stream existed";
        Func<int,string,string> line=(s,txt)=>"["+t.AddSeconds(s).ToString("yyyy-MM-dd HH:mm:ss.fff",System.Globalization.CultureInfo.InvariantCulture)+"] "+txt+"\n";
        string chunk=line(-1,frame)+line(1,stop)+line(2,start)+line(3,frame);
        Assert(!w.Read("partial\n"+line(-1,frame),t),"ignore old frames");
        Assert(w.Read(chunk,t.AddSeconds(3)) && w.Fresh==1,"new stream");
        w.Read(chunk,t.AddSeconds(4));
        Assert(w.Fresh==1 && !w.Upgrade(4000),"no duplicate");
        Assert(w.Read(chunk+line(4,frame),t.AddSeconds(4)) && w.Fresh==2,"second frame");
        Assert(!w.Upgrade(3499) && w.Upgrade(4000),"quick path");
        Assert(w.Read(line(5,frame),t.AddSeconds(5)) && w.Fresh==3,"rotation");
        Assert(!w.Read(line(6,stop),t.AddSeconds(6)) && w.Fresh==0,"stop");
        Assert(!w.Read(chunk,t.AddSeconds(6)),"ignore previous stream");
        Assert(!w.Read(line(7,frame),t.AddSeconds(15)),"stale frames");
        Assert(w.Upgrade(12000),"fallback threshold");
        Assert(!StreamWatch.Lost(17999,0) && StreamWatch.Lost(18001,0),"reconnect grace");
        Assert(!StreamWatch.Lost(25000,24000) && StreamWatch.Lost(35000,24000),"stream loss");
        var uninterrupted=new StreamWatch(t);
        string alive=line(1,frame)+line(2,frame)+line(3,frame);
        uninterrupted.Read(alive,t.AddSeconds(4));
        Assert(uninterrupted.Upgrade(4000),"ongoing stream without restart");
        uninterrupted.Read(alive+line(4,stop)+line(5,frame),t.AddSeconds(5));
        Assert(!uninterrupted.Upgrade(5000),"stop resets continuity");
        var buffered=new StreamWatch(t);
        buffered.Read(line(1,frame)+line(2,frame)+line(6,frame),t.AddSeconds(6));
        Assert(!buffered.Upgrade(6000),"ignore gaps");
        const string sync="clock_synchronization.cpp:245 HandleResponse: ClockSync updated,";
        const string stats="pico_connect_external.cpp:216 NotifyReceiveEvent: receive event UpdateDesktopStreamingStatisticsEvent, {video_stream_stats { description: \"4321\\000\" width: 3840 height: 2160 } content_type: kStreamingContentDesktop}";
        var idle=new StreamWatch(t);
        idle.Read(line(1,frame),t.AddSeconds(1));
        idle.ObserveStats(line(2,stats)+line(3,stats),t.AddSeconds(3),3840,2160);
        for(int second=10;second<=180;second+=10){
            var at=t.AddSeconds(second);
            Assert(!idle.Read(line(second,sync),at),"clock is not a rendered frame");
            idle.ObserveStats(line(second-1,stats)+line(second,stats),at,3840,2160);
            Assert(idle.IdleGrace(at,second*1000,6000),"active static desktop remains enabled");
        }
        Assert(idle.Fresh==0,"telemetry never permits a fast 4K switch");
        idle.Read(line(189,sync),t.AddSeconds(189));
        idle.ObserveStats(line(179,stats)+line(180,stats),t.AddSeconds(189),3840,2160);
        Assert(!idle.IdleGrace(t.AddSeconds(189),189000,6000),"stale statistics with clock only");
        idle.ObserveStats(line(189,stats)+line(190,stats),t.AddSeconds(190),3840,2160);
        Assert(idle.IdleGrace(t.AddSeconds(190),190000,6000),"current evidence after log rotation");
        idle.Read(line(191,stop)+line(191,frame)+line(192,sync),t.AddSeconds(192));
        idle.ObserveStats(line(191,stats)+line(192,stats),t.AddSeconds(192),3840,2160);
        Assert(!idle.IdleGrace(t.AddSeconds(192),192000,6000),"explicit stop overrides statistics");
        Assert(!idle.Read(line(193,frame),t.AddSeconds(194)),"late frame after a stop is ignored without restart");
        Assert(idle.Read(line(195,start)+line(196,frame),t.AddSeconds(196)),"legitimate stop-start during display change");
        foreach(string wrong in new[]{stats.Replace("4321","9000"),stats.Replace("3840","2560"),
            stats.Replace("2160","1440"),stats.Replace("Desktop","Other"),stats.Replace("video_stream_stats","other_stats"),"truncated", ""}){
            var other=new StreamWatch(t);
            other.Read(line(1,frame)+line(2,sync),t.AddSeconds(2));
            other.ObserveStats(line(1,stats)+line(2,stats),t.AddSeconds(2),3840,2160);
            other.Read(line(48,sync),t.AddSeconds(48));
            other.ObserveStats(line(47,wrong)+line(48,wrong),t.AddSeconds(48),3840,2160);
            Assert(!other.IdleGrace(t.AddSeconds(48),48000,6000),"reject mismatched or missing telemetry");
        }
        var stale=new StreamWatch(t);
        stale.Read(line(1,frame)+line(2,sync),t.AddSeconds(3));
        stale.ObserveStats(line(2,stats)+line(3,stats),t.AddSeconds(3),3840,2160);
        stale.ObserveStats(line(49,stats)+line(50,stats),t.AddSeconds(50),3840,2160);
        Assert(!stale.IdleGrace(t.AddSeconds(50),50000,6000),"stats cannot replace lost clock");
        var never=new StreamWatch(t);
        never.Read(line(39,sync),t.AddSeconds(40));
        never.ObserveStats(line(39,stats)+line(40,stats),t.AddSeconds(40),3840,2160);
        Assert(!never.IdleGrace(t.AddSeconds(40),40000,0),"no frame ever established");
        var one=new StreamWatch(t);
        one.Read(line(1,frame),t.AddSeconds(1));
        one.ObserveStats(line(2,stats),t.AddSeconds(2),3840,2160);
        one.Read(line(49,sync),t.AddSeconds(50));
        one.ObserveStats(line(49,stats)+line(49,stats),t.AddSeconds(50),3840,2160);
        Assert(!one.IdleGrace(t.AddSeconds(50),50000,6000),"duplicate event cannot provide continuing activity");
        one.ObserveStats(line(55,stats)+line(56,stats),t.AddSeconds(50),3840,2160);
        Assert(!one.IdleGrace(t.AddSeconds(50),50000,6000),"future events rejected");
        one.ObserveStats(line(49,stats)+line(50,stats),t.AddSeconds(50),3840,2160);
        one.Read(line(51,"ProcessPeerDisconnectFromPeerDeviceRequest:")+line(52,sync),t.AddSeconds(52));
        Assert(!one.IdleGrace(t.AddSeconds(52),52000,6000),"disconnect wins over a later clock");
        Console.WriteLine(count+" checks passed. No display changes.");
    }
}
