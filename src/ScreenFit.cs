using System;
using System.Drawing;

// Pure geometry: the result includes the phone and both fully revealed bars.
// WorkArea must exclude the taskbar; the caller chooses the current monitor.
static class ScreenFit {
    public static Rectangle Calculate(Rectangle workArea,double phoneAspect,int reservedTop,int reservedBottom,float dpiScale) {
        if(workArea.Width<1 || workArea.Height<1)return Rectangle.Empty;
        if(double.IsNaN(phoneAspect) || double.IsInfinity(phoneAspect) || phoneAspect<=0)phoneAspect=0.45;
        if(float.IsNaN(dpiScale) || float.IsInfinity(dpiScale) || dpiScale<=0)dpiScale=1;
        long reserved=(long)Math.Max(0,reservedTop)+Math.Max(0,reservedBottom);
        if(reserved>=workArea.Height)return Rectangle.Empty;

        int chrome=(int)reserved;
        int preferredMargin=(int)Math.Min(int.MaxValue/4.0,Math.Round(24.0*dpiScale));
        // Retain normal 24-DIP breathing room, but do not consume the useful
        // viewport on a small work area. Never force a minimum width offscreen.
        int marginX=Math.Min(preferredMargin,(workArea.Width-1)/4);
        int marginY=Math.Min(preferredMargin,(workArea.Height-chrome-1)/4);
        int availableWidth=workArea.Width-2*marginX;
        int availableHeight=workArea.Height-chrome-2*marginY;
        double width=Math.Min(availableWidth,availableHeight*phoneAspect);
        double height=width/phoneAspect;
        int phoneWidth=Math.Max(1,Math.Min(availableWidth,(int)Math.Round(width)));
        int phoneHeight=Math.Max(1,Math.Min(availableHeight,(int)Math.Round(height)));
        int hostHeight=phoneHeight+chrome;
        return new Rectangle(workArea.Left+(workArea.Width-phoneWidth)/2,
                             workArea.Top+(workArea.Height-hostHeight)/2,
                             phoneWidth,hostHeight);
    }
}
