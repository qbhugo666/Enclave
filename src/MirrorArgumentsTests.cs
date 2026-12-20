using System;

static class MirrorArgumentsTests {
    public static void Run() {
        var targets=new[]{DeviceTarget.Usb,DeviceTarget.Serial("192.168.50.2:5555",true)};
        string[] selectors={"-d","-s 192.168.50.2:5555"};
        int[] sizes={1280,1920,0},bitrates={8,12,16};
        int cases=0;
        for(int target=0;target<targets.Length;target++)
            for(int quality=0;quality<3;quality++)
                foreach(bool audio in new[]{false,true}) {
                    string actual=MirrorArguments.Build(targets[target],quality,audio);
                    // Preserve the video/transport contract; the frontend now owns keyboard/clipboard.
                    string baseline=selectors[target]+" --no-power-on --window-title=FeiDiKuai.Surface --window-borderless --no-window-aspect-ratio-lock --render-fit=stretched --window-x=-16000 --window-y=-16000 --window-width=400 --window-height=720 --print-fps --video-buffer=0 --video-codec=h264 --max-size="+sizes[quality]+" --video-bit-rate="+bitrates[quality]+"M"+(audio?"":" --no-audio");
                    int hoverCount=0;
                    foreach(string token in actual.Split(' '))if(token=="--no-mouse-hover")hoverCount++;
                    if(hoverCount!=1 || !actual.Contains(" --keyboard=disabled ") || !actual.Contains(" --no-clipboard-autosync ") || actual.Replace(" --no-mouse-hover","").Replace(" --keyboard=disabled","").Replace(" --no-clipboard-autosync","")!=baseline)
                        throw new Exception("Mirror video/transport contract changed or keyboard ownership is duplicated");
                    if(actual.Contains("--mouse=") || actual.Contains("auto-capture") || actual.Contains("--max-fps"))
                        throw new Exception("Mouse mode, capture or frame-rate behavior changed");
                    cases++;
                }
        Console.WriteLine("PASS: "+cases+" mirror argument cases: video/transport preserved, frontend owns keyboard/clipboard.");
    }
}
