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
    DateTime lastFrame, lastStart, lastStop;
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
    internal bool Live()
    {
        string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"PICO Connect\logs\ps_server\ps_service.log");
        try{
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            {
                file.Position=Math.Max(0,file.Length-262144);
                using(var reader=new StreamReader(file)) return Read(reader.ReadToEnd(),DateTime.Now);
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
            bool stop=line.Contains("StopDisplayStreaming: no video stream existed");
            bool start=line.Contains("StartDisplayStreaming: {{display_id:") ||
                (line.Contains("ProcessClientStartDisplayStreamingResponse: {request_id:") && line.Contains("Success"));
            bool frame=line.Contains("video_source_win.cpp") && line.Contains("ProcessRenderTexture:");
            if(!frame&&!start&&!stop)continue;
            DateTime at;
            if(!DateTime.TryParseExact(line.Substring(1,23),"yyyy-MM-dd HH:mm:ss.fff",
                CultureInfo.InvariantCulture,DateTimeStyles.None,out at))continue;
            if(at<=boundary || at<=lastStop || at>now.AddSeconds(1))continue;
            if(stop)
            {
                lastStop=at;
                fresh=0; continuous=0;
                lastStart=lastFrame=DateTime.MinValue;
            }
            if(start && at>lastStart){lastStart=at;fresh=0;continuous=0;}
            if(frame && at>lastFrame)
            {
                if(continuous==0 || (at-lastFrame).TotalSeconds>3){continuous=0;firstContinuous=at;}
                continuous++;
                lastFrame=at;
                if(lastStart>boundary && at>lastStart)fresh++;
            }
        }
        return (now-lastFrame).TotalSeconds<7 && lastFrame>boundary;
    }
}
