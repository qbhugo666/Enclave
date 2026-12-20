using System;
using System.Drawing;

static class ScreenFitTests {
    public static void Run() {
        var areas=new[]{
            new Rectangle(0,0,1920,1040),new Rectangle(0,0,2560,1400),
            new Rectangle(0,0,3840,2080),new Rectangle(-2560,40,2560,1400),
            new Rectangle(1800,-1440,1920,1400),new Rectangle(0,0,800,560),
            new Rectangle(-300,80,220,260)
        };
        int cases=0;
        foreach(var area in areas)foreach(float scale in new[]{0.75f,1f,1.25f,1.5f,2f})
            foreach(double aspect in new[]{0.45,0.4624277457,0.5625,16.0/9,1920.0/864}) {
                int top=(int)Math.Round(44*scale),bottom=(int)Math.Round(52*scale);
                Rectangle host=ScreenFit.Calculate(area,aspect,top,bottom,scale);
                if(host.IsEmpty || !area.Contains(host))throw new Exception("Fit escaped its monitor work area");
                int phoneHeight=host.Height-top-bottom;
                if(phoneHeight<1)throw new Exception("Fit consumed the phone viewport with control bars");
                if(Math.Abs(host.Width-phoneHeight*aspect)>1+aspect)
                    throw new Exception("Fit stretched the phone aspect ratio beyond pixel rounding");
                if(Math.Abs((host.Left-area.Left)*2+host.Width-area.Width)>1 || Math.Abs((host.Top-area.Top)*2+host.Height-area.Height)>1)
                    throw new Exception("Fit is not centered in the selected monitor");
                if(ScreenFit.Calculate(area,aspect,top,bottom,scale)!=host)throw new Exception("Fit is not deterministic");
                cases++;
            }

        // On a usual portrait phone, use the available screen height while
        // keeping the full top/bottom controls and an intentional outer margin.
        Rectangle portrait=ScreenFit.Calculate(areas[0],0.45,44,52,1);
        if(portrait.Top!=24 || portrait.Bottom!=1016 || portrait.Height!=992 || portrait.Width!=403)
            throw new Exception("Portrait fit no longer fills the useful 1080p height with safe margins");
        Rectangle landscape=ScreenFit.Calculate(areas[0],16.0/9,44,52,1);
        if(landscape.Height!=992 || landscape.Width<=1500 || landscape.Width>=1920)
            throw new Exception("Landscape fit is not large and safely contained");
        Rectangle narrow=ScreenFit.Calculate(new Rectangle(0,0,200,260),0.45,88,104,2);
        if(narrow.IsEmpty || narrow.Width>=240 || !new Rectangle(0,0,200,260).Contains(narrow))
            throw new Exception("A fixed minimum width pushes a small-screen fit offscreen");
        if(!ScreenFit.Calculate(new Rectangle(0,0,120,80),0.45,44,52,1).IsEmpty ||
           !ScreenFit.Calculate(Rectangle.Empty,0.45,44,52,1).IsEmpty)
            throw new Exception("Impossible work areas were not rejected safely");
        var fallback=ScreenFit.Calculate(areas[0],0.45,44,52,1);
        foreach(double invalid in new[]{0.0,-1,double.NaN,double.PositiveInfinity})
            if(ScreenFit.Calculate(areas[0],invalid,44,52,1)!=fallback)throw new Exception("Invalid stored aspect ratio is not handled safely");
        if(ScreenFit.Calculate(areas[0],0.45,44,52,float.NaN)!=fallback)
            throw new Exception("Invalid DPI scale is not handled safely");
        Console.WriteLine("PASS: "+cases+" fit-to-screen cases, full control-bar clearance, monitor centering, pixel-rounded aspect and small-screen containment.");
    }
}
