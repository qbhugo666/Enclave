using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Reflection;
using System.Windows.Forms;
using System.Collections.Generic;

// Original Lucide SVGs rendered at 4x; geometry and license are retained in assets/icons.
static class StandardIcons {
    static readonly Dictionary<string,Image> icons=new Dictionary<string,Image>();
    static Image Load(string name) {
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Enclave.Icons."+name+".png")) {
            if(stream==null)throw new InvalidOperationException("Missing icon resource: "+name);
            using(var image=Image.FromStream(stream))return new Bitmap(image);
        }
    }
    static StandardIcons(){Application.ApplicationExit+=(s,e)=>{foreach(var icon in icons.Values)icon.Dispose();icons.Clear();};}
    public static void Draw(Graphics graphics,string name,RectangleF rectangle,Color color,float opacity=1) {
        Image icon;if(!icons.TryGetValue(name,out icon))icons.Add(name,icon=Load(name));
        using(var attributes=new ImageAttributes()) {
            var matrix=new ColorMatrix();matrix.Matrix00=color.R/255f;matrix.Matrix11=color.G/255f;matrix.Matrix22=color.B/255f;matrix.Matrix33=Math.Max(0,Math.Min(1,opacity));
            attributes.SetColorMatrix(matrix);
            graphics.DrawImage(icon,Rectangle.Round(rectangle),0,0,icon.Width,icon.Height,GraphicsUnit.Pixel,attributes);
        }
    }
}
