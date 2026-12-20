using System;
using System.Drawing;
using System.Runtime.InteropServices;

// System-DPI aware process: use one unit system for text, targets and chrome.
static class UiMetrics {
    public static readonly float Scale;
    [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    static UiMetrics(){Scale=Math.Max(1,GetDpiForSystem()/96f);}
    public static int Px(float dip){return Math.Max(1,(int)Math.Round(dip*Scale));}
}
