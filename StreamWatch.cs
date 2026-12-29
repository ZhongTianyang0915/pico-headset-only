using System;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;

internal sealed class StreamWatch
{
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_List_SizeW(out uint size,string filter,uint flags);
    [DllImport("cfgmgr32.dll",CharSet=CharSet.Unicode)]
    static extern int CM_Get_Device_ID_ListW(string filter,[Out] char[] data,uint size,uint flags);
    internal static bool Usb()
    {
        uint n;
        if(CM_Get_Device_ID_List_SizeW(out n,"USB",0x101)!=0 || n>4000000 || n<2)return false;
        var buffer=new char[n];
        if(CM_Get_Device_ID_ListW("USB",buffer,n,0x101)!=0)return false;
        foreach(var id in new string(buffer).Split('\0'))
            if(id.StartsWith(@"USB\VID_2D40&PID_",StringComparison.OrdinalIgnoreCase)
                && (id.Contains("PID_00C1")||id.Contains("PID_00C5")||id.Contains("PID_00CE")))return true;
        return false;
    }

    readonly DateTime boundary;
    DateTime lastFrame, lastStart, lastStop, lastClock;

    // Match desktop telemetry to the one active display while real frames are
    // still arriving. The opaque session token is never written to disk.
    string desktopToken;
    int boundWidth,boundHeight;
    DateTime sampleTime,previousSample;
    static readonly System.Text.RegularExpressions.Regex Stats =
        new System.Text.RegularExpressions.Regex(
            @"\bvideo_stream_stats\s*\{\s*description:\s*""([0-9]{1,20})(?:\\000)?""[^}\r\n]{0,1024}?\bwidth:\s*(\d{1,5})\s+height:\s*(\d{1,5})\b",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    void InvalidateDesktop()
    {
        desktopToken=null;
        sampleTime=previousSample=DateTime.MinValue;
    }
    // A generic render marker can belong to the laptop after a mode change.
    // Before disabling it, require fresh, repeated evidence of the QHD target.
    DateTime lastTransition;
    static readonly System.Text.RegularExpressions.Regex PositiveRate =
        new System.Text.RegularExpressions.Regex(@"\bframe_rate:\s*[1-9][0-9]{0,3}\b",
            System.Text.RegularExpressions.RegexOptions.CultureInvariant);
    internal bool TargetReady(string text,DateTime now)
    {
        DateTime since=boundary;
        if(lastStart>since)since=lastStart;
        if(lastStop>since)since=lastStop;
        if(lastTransition>since)since=lastTransition;
        if(lastFrame<=since || lastFrame>now || (now-lastFrame).TotalSeconds>=7)return false;
        string token=null;
        DateTime first=DateTime.MinValue,latest=DateTime.MinValue;
        foreach(string line in text.Split('\n')){
            if(line.Length<25 || line[0]!='[' ||
               !line.Contains("NotifyReceiveEvent: receive event UpdateDesktopStreamingStatisticsEvent,") ||
               !line.Contains("content_type: kStreamingContentDesktop"))continue;
            DateTime at;
            if(!DateTime.TryParseExact(line.Substring(1,23),"yyyy-MM-dd HH:mm:ss.fff",
               CultureInfo.InvariantCulture,DateTimeStyles.None,out at) ||
               at<=since || at>now || (now-at).TotalSeconds>4 || at<latest)continue;
            string candidate=null;
            int matches=0;
            foreach(System.Text.RegularExpressions.Match m in Stats.Matches(line)){
                if(m.Groups[2].Value!="2560" || m.Groups[3].Value!="1440")continue;
                matches++;
                if(PositiveRate.IsMatch(m.Value))candidate=m.Groups[1].Value;
            }
            if(matches!=1 || candidate==null){
                token=null;first=DateTime.MinValue;latest=at;
                continue;
            }
            if(candidate!=token || (at-latest).TotalMilliseconds>2000)first=at;
            token=candidate;latest=at;
        }
        return token!=null && (latest-first).TotalMilliseconds>=650 &&
            (now-latest).TotalMilliseconds<=1750;
    }
    internal bool ReadyToSwitch()
    {
        if(!Live())return false;
        string root=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach(string app in new[]{"PICO Connect TMP","PICO Connect"}){
            string path=Path.Combine(root,app,"logs","pico_connect_sdk.log");
            try{
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    file.Position=Math.Max(0,file.Length-262144);
                    using(var reader=new StreamReader(file)){
                        string events=reader.ReadToEnd();
                        // The log writer can keep the mtime stale while appending.
                        // Trust the timestamps in complete desktop events instead.
                        if(TargetReady(events,DateTime.Now))return true;
                    }
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        return false;
    }
    internal void ObserveStats(string text,DateTime now,int width,int height)
    {
        if(width!=boundWidth || height!=boundHeight) {
            InvalidateDesktop();
            boundWidth=width; boundHeight=height;
        }
        if(lastFrame<=boundary || lastFrame<=lastStop || lastFrame<lastStart ||
           !((width==3840 && height==2160) || (width==2560 && height==1440)))return;
        string w=width.ToString(CultureInfo.InvariantCulture),h=height.ToString(CultureInfo.InvariantCulture);
        foreach(string line in text.Split('\n')) {
            if(line.Length<25 || line[0]!='[' ||
               !line.Contains("NotifyReceiveEvent: receive event UpdateDesktopStreamingStatisticsEvent,") ||
               !line.Contains("content_type: kStreamingContentDesktop"))continue;
            DateTime at;
            if(!DateTime.TryParseExact(line.Substring(1,23),"yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture,DateTimeStyles.None,out at))continue;
            if(at<=boundary || at<=lastStop || at<lastStart || at<=sampleTime ||
               at>now.AddSeconds(1) || (now-at).TotalSeconds>6)continue;
            var match=Stats.Match(line);
            if(!match.Success || match.Groups[2].Value!=w || match.Groups[3].Value!=h ||
               match.NextMatch().Success)continue;
            string token=match.Groups[1].Value;
            if(desktopToken==null){
                if(Math.Abs((at-lastFrame).TotalSeconds)>7)continue;
                desktopToken=token;
            }
            if(token!=desktopToken)continue;
            previousSample=sampleTime;
            sampleTime=at;
        }
    }

    internal void PollDesktop(DateTime now,int width,int height)
    {
        // Avoid reading a second log on busy desktops once the stream is bound.
        if(desktopToken!=null && width==boundWidth && height==boundHeight &&
           (now-lastFrame).TotalSeconds<7)return;
        string root=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        foreach(string app in new[]{"PICO Connect TMP","PICO Connect"}){
            string path=Path.Combine(root,app,"logs","pico_connect_sdk.log");
            try{
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    if(file.Length==0 || (now-File.GetLastWriteTime(path)).TotalSeconds>8)continue;
                    file.Position=Math.Max(0,file.Length-131072);
                    using(var reader=new StreamReader(file))ObserveStats(reader.ReadToEnd(),now,width,height);
                }
                if(desktopToken!=null)return;
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }

    // USB and display layout are checked by the caller. Clock replies alone
    // can bridge short gaps, but they also continue after video is stopped.
    internal bool IdleGrace(DateTime now,long elapsed,long lastSeen)
    {
        double age=(now-lastClock).TotalSeconds;
        if(lastSeen<=0 || lastFrame<=boundary || lastFrame<=lastStop || lastFrame<lastStart ||
           lastClock<=lastFrame || age< -1 || age>14)return false;
        if(elapsed-lastSeen<30000)return true;
        return desktopToken!=null && previousSample>lastFrame && sampleTime>previousSample &&
            (now-previousSample).TotalSeconds<=6 && (sampleTime-now).TotalSeconds<=1;
    }
    int fresh;
    DateTime firstContinuous;
    int continuous;
    internal StreamWatch(DateTime after) { boundary=after; }
    internal int Fresh { get {return fresh;} }
    internal bool Upgrade(long elapsed) { return elapsed>=12000 || (elapsed>=3500 &&
            (fresh>=2 || (continuous>=3 && (lastFrame-firstContinuous).TotalSeconds>=2))); }
    internal static bool Lost(long elapsed, long lastSeen)
    {
        return elapsed>18000 && elapsed-lastSeen>9000;
    }
    // The service can write under ProgramData or the current user profile.
    // Resolve once per activation. Each subsequent phase starts with fresh
    // counters and reopens only the chosen path, including after rotation.
    readonly string servicePath;
    internal StreamWatch(DateTime after,string path) : this(after) { servicePath=path; }

    internal static string FindService()
    {
        const string log=@"PICO Connect\logs\ps_server\ps_service.log";
        return FindService(
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),log),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),log),
            DateTime.Now);
    }

    internal static string FindService(string common,string user,DateTime now)
    {
        var shared=new StreamWatch(DateTime.MinValue,common);
        if(shared.LiveAt(now))return common;
        // A recently active service without a live frame may have stopped.
        // Never revive it with a leftover frame or start from the other file.
        DateTime cutoff=now.AddSeconds(-14);
        if(shared.lastStop>=cutoff || shared.lastStart>=cutoff ||
           shared.lastClock>=cutoff || shared.lastTransition>=cutoff)return null;
        var legacy=new StreamWatch(DateTime.MinValue,user);
        return legacy.LiveAt(now) ? user : null;
    }

    internal bool Live() { return LiveAt(DateTime.Now); }
    internal bool LiveAt(DateTime now)
    {
        if(String.IsNullOrEmpty(servicePath))return false;
        try{
            using(var file=new FileStream(servicePath,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                file.Position=Math.Max(0,file.Length-262144);
                using(var reader=new StreamReader(file)){
                    string text=reader.ReadToEnd();
                    int end=text.LastIndexOf('\n');
                    if(end<0)return false;
                    if(end+1<text.Length)text=text.Substring(0,end+1);
                    return Read(text,now);
                }
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return false;
    }

    // Process only render markers newer than this switch. Re-reading the
    // same chunk must not count old frames or replay an earlier stop event.
    internal bool Read(string text,DateTime now)
    {
        foreach(var line in text.Split('\n'))
        {
            if(line.Length<25 || line[0]!='[')continue;
            bool stop=line.Contains("StopDisplayStreaming: no video stream existed") ||
                line.Contains("StopDisplayStreaming: stop_all=1") ||
                line.Contains("ProcessPeerDisconnectFromPeerDeviceRequest:") ||
                line.Contains("reason=USB Device Disconnected");
            bool clock=line.Contains("clock_synchronization.cpp:") && line.Contains("ClockSync updated,");
            bool start=line.Contains("StartDisplayStreaming: {{display_id:") ||
                (line.Contains("ProcessClientStartDisplayStreamingResponse: {request_id:") && line.Contains("Success"));
            bool frame=line.Contains("video_source_win.cpp") && line.Contains("ProcessRenderTexture:");
            bool transition=line.Contains("StopDisplayStreaming: stop_all=0");
            if(!frame&&!start&&!stop&&!clock&&!transition)continue;
            DateTime at;
            if(!DateTime.TryParseExact(line.Substring(1,23),"yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture,DateTimeStyles.None,out at))continue;
            if(at<=boundary || at<=lastStop || at>now.AddSeconds(1))continue;
            if(stop)
            {
                lastStop=at;InvalidateDesktop();
                fresh=0; continuous=0;
                lastStart=lastFrame=lastClock=DateTime.MinValue;
            }
            if(transition && at>lastTransition)lastTransition=at;
            if(clock && at>lastClock)lastClock=at;
            if(start && at>lastStart){lastStart=at;fresh=0;continuous=0;InvalidateDesktop();}
            if(frame && at>lastFrame && (lastStop==DateTime.MinValue || lastStart>lastStop))
            {
                if(continuous==0 || (at-lastFrame).TotalSeconds>3){continuous=0;firstContinuous=at;}
                continuous++;
                lastFrame=at;
                if(lastStart>boundary && at>lastStart)fresh++;
            }
        }
        return (now-lastFrame).TotalSeconds<7 && (now-lastFrame).TotalSeconds>=-1 && lastFrame>boundary;
    }
}
