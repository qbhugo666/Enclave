using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using IPhoneMirror.App;
using Windows.Media.Ocr;

// Synthetic reference screens generated in memory. No saved user screenshots.
internal static class MirrorScenes
{
    internal const int W=640,H=1380;
    internal static BitmapSource Scene(int stage, string name, bool duplicate=false, bool move=false)
    {
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()) {
            var panel=new SolidColorBrush(Color.FromRgb(42,60,100));
            dc.DrawRectangle(panel,null,new Rect(0,0,W,H));
            if(stage==0)dc.DrawEllipse(Brushes.White,null,new(320,300),24,24);
            var pen=new Pen(Brushes.White,3);
            void Icon(double x,double y) {
                dc.DrawRoundedRectangle(null,new Pen(Brushes.LightSteelBlue,4.5),new Rect(x,y,39,30),4,4);
                dc.DrawRoundedRectangle(panel,new Pen(Brushes.White,4.5),new Rect(x+11,y+11,39,30),4,4);
            }
            void Text(string value,double x,double y) {
                var text=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                    new Typeface("Segoe UI"),28,Brushes.White,1.0);
                dc.DrawText(text,new Point(x,y));
            }
            if(stage==1 || stage==4) {
                dc.DrawLine(pen,new(60,58),new(80,58));
                dc.DrawLine(pen,new(70,48),new(70,68));
                dc.DrawEllipse(null,pen,new(570,58),11,11);
                dc.DrawLine(pen,new(570,46),new(570,58));
            }
            if(stage is 1 or 3) {
                Icon(move?450:225,790);
                if(duplicate) Icon(100,530);
            }
            if(stage==2) {
                Icon(295,452);
                Text("Screen Mirroring",200,515);
                Text(name,116,645);
                if(duplicate)Text(name,116,747);
            }
        }
        var bmp=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
        bmp.Render(visual);bmp.Freeze();
        return bmp;
    }

    internal static byte[] Png(int stage,string name)
    {
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(Scene(stage,name)));
        using var buffer=new MemoryStream();
        encoder.Save(buffer);
        return buffer.ToArray();
    }

    static EnclaveOneTap.Frame Grey(BitmapSource scene)
    {
        var bmp=new FormatConvertedBitmap(scene,PixelFormats.Bgra32,null,0);
        byte[] values=new byte[bmp.PixelWidth*bmp.PixelHeight];
        byte[] rgb=new byte[values.Length*4];
        bmp.CopyPixels(rgb,bmp.PixelWidth*4,0);
        for(int k=0;k<values.Length;k++)values[k]=(byte)((rgb[k*4]+rgb[k*4+1]*2+rgb[k*4+2])/4);
        return new(values,bmp.PixelWidth,bmp.PixelHeight,Environment.TickCount64);
    }

    internal static async Task Check() {
        // Optional reference crops from Apple's 102661 support illustrations.
        // They contain a bezel and only part of the screen. The first illustration
        // magnifies the icon, so only check its header, not the callout.
        if(Environment.GetEnvironmentVariable("ENCLAVE_QA_REFERENCE") is string location) {
            foreach (string source in new[]{"mirror","screen-mirroring"}) {
                var original=new BitmapImage(new Uri(Path.Combine(location,source+".png")));
                var crop=Grey(new CroppedBitmap(original,new Int32Rect(85,80,590,970)));
                var panel=EnclaveOneTap.HasControlCenter(crop);
                var header=EnclaveOneTap.FindGlyph(crop,true);
                Console.WriteLine($"Reference {source}: panel={panel}, picker={header}");
                if(panel!=(source=="mirror") || header.HasValue!=(source=="screen-mirroring"))
                    throw new Exception("Official reference markers");
            }
        }
        var name="Enclave 874592";
        var ocr=OcrEngine.TryCreateFromUserProfileLanguages();
        if(ocr!=null && Environment.GetEnvironmentVariable("ENCLAVE_QA_NAMES")=="1") {
            int failed=0;
            var rng=new Random(014);
            for(int k=0;k<200;k++) {
                string generated="Enclave "+new string(Enumerable.Range(0,6)
                    .Select(_=>EnclaveOneTap.Digits[rng.Next(EnclaveOneTap.Digits.Length)]).ToArray());
                using var input=new MemoryStream(Png(2,generated));
                var decoded=new PngBitmapDecoder(input,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.OnLoad);
                var shot=Grey(decoded.Frames[0]);
                var response=await EnclaveOneTap.ReadRow(shot,EnclaveOneTap.FindGlyph(shot,true)!.Value,ocr,generated);
                if(response.row==null){failed++;Console.WriteLine("Unrecognized synthetic label "+generated);}
            }
            Console.WriteLine("Synthetic label failures "+failed+"/200");
            if(failed!=0)throw new Exception("Some locally simulated labels were unreadable.");
        }
        foreach (bool move in new[]{false,true}) {
            var controls=Grey(Scene(1,name,move:move));
            if(!EnclaveOneTap.HasControlCenter(controls))throw new Exception("Missing Control Center markers");
            var button=EnclaveOneTap.FindGlyph(controls,false);
            if(button==null || Math.Abs(button.Value.X*W-(move?475:250))>5)throw new Exception("Mirror icon");
        }
        if(EnclaveOneTap.HasControlCenter(Grey(Scene(3,name))) ||
           EnclaveOneTap.FindGlyph(Grey(Scene(1,name,true)),false)!=null ||
           EnclaveOneTap.FindGlyph(Grey(Scene(4,name)),false)!=null)throw new Exception("Ambiguous icon or missing context");
        if(ocr==null){Console.WriteLine("No local OCR installed, manual fallback only.");return;}
        // Regression: width=640 used to fall back to the narrower client
        // width while a wireless session was attaching. Recreate both decodes.
        foreach(int width in new[]{480,EnclaveDirectDisplay.AnalysisWidth(640)}) {
            const string sample="Enclave 269529";
            using var input=new MemoryStream(Png(2,sample));
            var image=new BitmapImage();
            image.BeginInit();image.StreamSource=input;image.DecodePixelWidth=width;
            image.CacheOption=BitmapCacheOption.OnLoad;
            image.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
            image.EndInit();
            var shot=Grey(image);
            var header=EnclaveOneTap.FindGlyph(shot,true)??throw new Exception("Receiver header missing");
            var point=(await EnclaveOneTap.ReadRow(shot,header,ocr,sample)).row;
            Console.WriteLine($"Synthetic receiver on {width}px: {point.HasValue}");
            if(width==EnclaveDirectDisplay.AnalysisWidth(640) && point==null)throw new Exception("Lost the target at analysis width");
        }
        foreach(var variant in new[]{"match","wrong","duplicate","suffix"}) {
            var picker=Grey(Scene(2,variant=="wrong"?"Enclave 874591":variant=="suffix"?name+"1":name,variant=="duplicate"));
            var header=EnclaveOneTap.FindGlyph(picker,true)??throw new Exception("Missing picker");
            var result=await EnclaveOneTap.ReadRow(picker,header,ocr,name);
            if((result.row!=null)!=(variant=="match"))throw new Exception("OCR "+variant);
        }
        Console.WriteLine("PASS: relocated button, missing/duplicate control and Windows OCR exact, wrong, duplicate and partial receiver.");
    }
}
