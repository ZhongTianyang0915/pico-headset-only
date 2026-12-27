using System;
using System.Runtime.InteropServices;

// Query active paths only. Changes use session-local SetDisplayConfig flags,
// never SDC_SAVE_TO_DATABASE. No devices are disabled in Device Manager.
internal sealed class Layout
{
    const int PathSize = 72, ModeSize = 64, Target = 20;
    const int SourceIndex = 12, TargetIndex = Target + 12;
    const int Width = 16, Height = 20, X = 28, Y = 32;
    const uint Active = 2, Supplied = 0x20, AllowChanges = 0x400, Validate = 0x40, Apply = 0x80;
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint flags, out uint n, out uint m);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint flags, ref uint n, [In,Out] byte[] paths, ref uint m, [In,Out] byte[] modes, IntPtr topology);
    [DllImport("user32.dll")] static extern int SetDisplayConfig(uint n, byte[] paths, uint m, byte[] modes, uint flags);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo([In,Out] byte[] data);

    uint n, m;
    byte[] paths, modes;
    int panel = -1, pico = -1;
    string picoKey;
    internal string Summary = "";
    internal bool HasPanel { get { return panel >= 0; } }
    internal bool OnlyPico { get { return n == 1 && pico >= 0; } }
    internal bool Is4K { get { return IsSize(3840,2160); } }
    internal bool IsQhd { get { return IsSize(2560,1440); } }
    internal bool PanelIsQhd { get { return panel>=0 && Get(modes,Source(panel)+Width)==2560 && Get(modes,Source(panel)+Height)==1440; } }
    internal bool Pair {
        get { return n == 2 && HasPanel && pico >= 0 && Source(panel) != Source(pico); }
    }
    internal bool SamePico(Layout before) { return pico >= 0 && picoKey == before.picoKey; }

    static int Get(byte[] a, int offset) { return BitConverter.ToInt32(a,offset); }
    static void Put(byte[] a, int offset, int v) { Buffer.BlockCopy(BitConverter.GetBytes(v),0,a,offset,4); }
    int Source(int i)
    {
        int s = Get(paths,i*PathSize+SourceIndex);
        if(s < 0 || s >= m || Get(modes,s*ModeSize) != 1)
            throw new UserFacingException(PicoHeadsetOnly.T("Windows did not report a display source.",
                "Windows 未报告显示源。","Windows 未回報顯示來源。"));
        return s*ModeSize;
    }
    bool IsSize(int w,int h)
    {
        return pico >= 0 && Get(modes,Source(pico)+Width) == w && Get(modes,Source(pico)+Height) == h;
    }
    internal static string Classify(int technology, string device)
    {
        // LVDS, embedded DisplayPort, embedded UDI, internal.
        if(technology==6 || technology==11 || technology==13 || technology==int.MinValue)
            return "internal";
        if(device.IndexOf("#BTD0001#",StringComparison.OrdinalIgnoreCase)>=0) return "PICO";
        return "other";
    }

    internal Layout()
    {
        for(int retry=0; retry<4; retry++)
        {
            if(GetDisplayConfigBufferSizes(Active,out n,out m)!=0)
                throw new UserFacingException(PicoHeadsetOnly.T("Could not read the display configuration.",
                    "无法读取显示配置。","無法讀取螢幕設定。"));
            paths = new byte[n*PathSize];
            modes = new byte[m*ModeSize];
            int rc = QueryDisplayConfig(Active,ref n,paths,ref m,modes,IntPtr.Zero);
            if(rc==122) continue;
            if(rc!=0)throw new UserFacingException(PicoHeadsetOnly.T("Windows could not read the display configuration.",
                "Windows 无法读取显示配置。","Windows 無法讀取螢幕設定。")+" (QueryDisplayConfig "+rc+")");
            for(int i=0;i<n;i++)
            {
                // DISPLAYCONFIG_TARGET_DEVICE_NAME: header, friendly name, device path.
                int o=i*PathSize;
                byte[] b=new byte[420];
                Put(b,0,2); Put(b,4,b.Length);
                Buffer.BlockCopy(paths,o+Target,b,8,12);
                int result=DisplayConfigGetDeviceInfo(b);
                string key=System.Text.Encoding.Unicode.GetString(b,164,256).TrimEnd('\0');
                string kind=result==0 ? Classify(Get(paths,o+Target+16),key) : "unknown";
                if(kind=="internal") panel=i;
                if(kind=="PICO") { pico=i; picoKey=key; }
                int s=Source(i);
                Summary+=" "+kind+" "+Get(modes,s+Width)+"x"+Get(modes,s+Height)+" @"+Get(modes,s+X)+","+Get(modes,s+Y);
            }
            return;
        }
        throw new UserFacingException(PicoHeadsetOnly.T("The display layout is changing. Try again when it settles.",
            "显示布局正在变化，请稍后重试。","螢幕配置正在變更。請等變更完成再試一次。"));
    }
    static uint Flags(bool check) { return Supplied | AllowChanges | (check ? Validate : Apply); }
    static void Resize(byte[] p,int o,byte[] data,int source,int w,int h)
    {
        Put(data,source+Width,w); Put(data,source+Height,h);
        // Invalidate target timings so Windows selects a compatible mode.
        Put(p,o+TargetIndex,-1);
        Put(p,o+48,0); Put(p,o+52,0); Put(p,o+56,0);
    }
    internal bool IsPrimary {
        get {return pico>=0 && Get(modes,Source(pico)+X)==0 && Get(modes,Source(pico)+Y)==0;}
    }
    // Translate both source rectangles by the same vector. Moving the PICO
    // source to (0,0) makes it primary without removing the laptop path.
    internal int Promote(bool check)
    {
        if(!Pair)return -1;
        if(IsPrimary)return 0;
        byte[] data=(byte[])modes.Clone();
        int dx=Get(modes,Source(pico)+X), dy=Get(modes,Source(pico)+Y);
        for(int i=0;i<2;i++){
            int s=Source(i);
            Put(data,s+X,Get(modes,s+X)-dx);
            Put(data,s+Y,Get(modes,s+Y)-dy);
        }
        return SetDisplayConfig(n,(byte[])paths.Clone(),m,data,Flags(check));
    }
    internal int LowerVirtual(bool check)
    {
        if(!Pair) return -1;
        byte[] p=(byte[])paths.Clone(), data=(byte[])modes.Clone();
        Resize(p,pico*PathSize,data,Source(pico),2560,1440);
        return SetDisplayConfig(n,p,m,data,Flags(check));
    }
    internal int Single(bool headset, bool check, bool force4K=false)
    {
        int i=headset ? pico : panel;
        if(i<0 || (force4K && !headset))return -1;
        byte[] p=new byte[PathSize];
        Buffer.BlockCopy(paths,i*PathSize,p,0,PathSize);
        int t=force4K ? -1 : Get(p,TargetIndex);
        if(t>=m) return -1;
        byte[] data=new byte[t<0 ? ModeSize : 2*ModeSize];
        Buffer.BlockCopy(modes,Source(i),data,0,ModeSize);
        if(force4K) Resize(p,0,data,0,3840,2160);
        Put(data,X,0); Put(data,Y,0); Put(p,SourceIndex,0);
        if(t>=0)
        {
            Buffer.BlockCopy(modes,t*ModeSize,data,ModeSize,ModeSize);
            Put(p,TargetIndex,1);
        }
        return SetDisplayConfig(1,p,(uint)data.Length/ModeSize,data,Flags(check));
    }
    internal int Both(bool check) { return SetDisplayConfig(n,paths,m,modes,Flags(check)); }
    internal static void Recover()
    {
        if(new Layout().OnlyPico) SetDisplayConfig(0,null,0,null,Apply|1);
    }
}
