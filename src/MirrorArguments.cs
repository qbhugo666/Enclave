static class MirrorArguments {
    public static string Build(DeviceTarget target,int quality,bool audio) {
        // Keep touch gestures unchanged; avoid injecting idle mouse-hover events.
        return target.Selector+" --no-power-on --no-mouse-hover --no-clipboard-autosync --keyboard=disabled --window-title="+Native.SurfaceTitle+" --window-borderless --no-window-aspect-ratio-lock --render-fit=stretched --window-x=-16000 --window-y=-16000 --window-width=400 --window-height=720 --print-fps --video-buffer=0 --video-codec=h264 --max-size="+StreamPreset.Size(quality)+" --video-bit-rate="+StreamPreset.Bitrate(quality)+"M"+(audio?"":" --no-audio");
    }
}
