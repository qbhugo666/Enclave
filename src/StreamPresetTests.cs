using System;

static class StreamPresetTests {
    public static void Run(){
        if(StreamPreset.ParseRenderedFps("INFO: 112 fps (+8 frames skipped)")!=112||StreamPreset.ParseRenderedFps("INFO: 0 fps")!=0||StreamPreset.ParseRenderedFps("FPS counter started")!=-1)throw new Exception("Rendered FPS parse mismatch");
        Console.WriteLine("PASS: actual rendered FPS parsing.");
    }
}
