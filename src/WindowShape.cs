using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;

sealed class PhoneCorners {
    public int Width,Height;
    public readonly int[] Radii=new int[4];
    public static PhoneCorners FromCache(int width,int height,int[] radii) {
        if(width<1 || height<1 || radii==null || radii.Length!=4)return null;
        var profile=new PhoneCorners {Width=width,Height=height};
        for(int i=0;i<4;i++){if(radii[i]<0 || radii[i]>Math.Min(width,height)/2)return null;profile.Radii[i]=radii[i];}
        return profile;
    }
    public static PhoneCorners Parse(string text) {
        PhoneCorners result=null;
        foreach(Match block in Regex.Matches(text??"",@"DisplayFrames w=(\d+) h=(\d+)[\s\S]*?mRoundedCorners=RoundedCorners\{\[(.*?)\]\}")) {
            var p=new PhoneCorners {Width=int.Parse(block.Groups[1].Value),Height=int.Parse(block.Groups[2].Value)};
            string[] names={"TopLeft","TopRight","BottomRight","BottomLeft"};bool valid=true,positive=false;
            for(int i=0;i<4;i++) {
                var m=Regex.Match(block.Groups[3].Value,@"position="+names[i]+@", radius=(\d+)");
                if(!m.Success){valid=false;break;}
                p.Radii[i]=int.Parse(m.Groups[1].Value);positive|=p.Radii[i]>0;
                if(p.Radii[i]>Math.Min(p.Width,p.Height)/2)valid=false;
            }
            if(valid && positive && p.Width>0 && p.Height>0)result=p;
        }
        return result;
    }
    public static Region RegionFor(Size size,PhoneCorners p) {
        if(size.Width<2 || size.Height<2)return null;
        float scale=0;
        if(p!=null && Math.Abs((double)size.Width/size.Height-(double)p.Width/p.Height)<0.03)
            scale=Math.Min((float)size.Width/p.Width,(float)size.Height/p.Height);
        using(var path=new GraphicsPath()) {
            for(int i=0;i<4;i++) {
                float r=Math.Min(Math.Min(size.Width,size.Height)/2f,scale>0?p.Radii[i]*scale:10);
                float d=Math.Max(0.1f,r*2);
                float x=(i==1 || i==2)?size.Width-d:0,y=i>=2?size.Height-d:0;
                path.AddArc(x,y,d,d,180+i*90,90);
            }
            path.CloseFigure();return new Region(path);
        }
    }
}
