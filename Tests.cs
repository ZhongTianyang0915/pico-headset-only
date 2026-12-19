using System;

class Tests
{
    static int count;
    static void Assert(bool pass, string test)
    {
        if(!pass)throw new Exception(test);
        count++;
    }

    static void Main()
    {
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
        Console.WriteLine(count+" checks passed. No display changes.");
    }
}
