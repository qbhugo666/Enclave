using System;
using System.Text.RegularExpressions;

static class StreamPreset {
    public static int Size(int quality){return new[]{1280,1920,0}[Math.Max(0,Math.Min(2,quality))];}
    public static int Bitrate(int quality){return new[]{8,12,16}[Math.Max(0,Math.Min(2,quality))];}
    public static int ParseRenderedFps(string text){var m=Regex.Match(text??"",@"\b(\d{1,4}) fps\b");int n;return m.Success&&int.TryParse(m.Groups[1].Value,out n)&&n<=1000?n:-1;}
}
