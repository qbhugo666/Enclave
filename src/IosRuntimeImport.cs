#if ENCLAVE_PUBLIC
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows.Forms;

// Only an explicit local file selection can add the separately licensed runtime.
// Keep the ZIP open between digest verification and the last read.
internal static class IosRuntimeImport {
    const string ArchiveRoot="iPhoneMirror-v1.8.5-pre4-win-x64/";
    const string Digest="B527E7887C5374BB8BE2B5454B827EDF1863C50895A8BF1DC9E36B1900CCB114";
    const string Release="https://github.com/RayrenSX/iPhoneMirror/releases/tag/v1.8.5-pre4";
    const string Marker="import-pre4.complete";
    internal static bool Ready(string target) {
        return File.Exists(Path.Combine(target,Marker)) &&
            File.Exists(Path.Combine(target,@"Wireless\Enclave.iOS.AirPlay.exe")) &&
            File.Exists(Path.Combine(target,@"tools\iUsbBridge.exe")) &&
            File.Exists(Path.Combine(target,"iPhoneMirror.Driver.exe"));
    }
    static string Destination(string name) {
        if(name=="Wireless/iPhoneMirror.WirelessHost.exe")return "Wireless/Enclave.iOS.AirPlay.exe";
        return name;
    }
    internal static int Import(string path,string target) {
        if(Ready(target))return 0;
        using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read))
        using(var sha=SHA256.Create()) {
            if(input.Length!=245987382 || BitConverter.ToString(sha.ComputeHash(input)).Replace("-","")!=Digest)
                throw new InvalidDataException("请选原作者发布的 v1.8.5-pre4 Windows x64 原始 ZIP。");
            input.Position=0;
            using(var zip=new ZipArchive(input,ZipArchiveMode.Read)) {
                var stage=Path.Combine(target,".import-"+Guid.NewGuid().ToString("N"));
                var files=new List<string>();
                var moved=new List<string>();
                Directory.CreateDirectory(stage);
                try {
                    foreach(string name in File.ReadAllLines(Path.Combine(target,"import-pre4.txt"))) {
                        if(name.Length==0)continue;
                        var file=zip.GetEntry(ArchiveRoot+name);
                        if(file==null||file.Name.Length==0||name.Contains("..")||name.Contains(":")||name.Contains("\\")||name.StartsWith("/"))
                            throw new InvalidDataException("组件清单与原始文件不一致，请重新安装飞地。");
                        string relative=Destination(name);
                        string output=Path.Combine(stage,relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(output));
                        using(var extract=file.Open())
                        using(var stream=new FileStream(output,FileMode.CreateNew,FileAccess.Write))extract.CopyTo(stream);
                        files.Add(relative);
                    }
                    foreach(string name in new[]{"Wireless/Enclave.iOS.AirPlay.exe","tools/iUsbBridge.exe","tools/iUsbBridge.runtime.json","iPhoneMirror.Driver.exe","libusb0.dll"})
                        if(!files.Contains(name))throw new InvalidDataException("组件清单不完整，请重新安装飞地。");
                    foreach(string name in files) {
                        string final=Path.Combine(target,name);
                        string staged=Path.Combine(stage,name);
                        string dir=Path.GetDirectoryName(final);
                        for(var parent=new DirectoryInfo(dir);parent!=null;parent=parent.Parent) {
                            if(parent.Exists&&(parent.Attributes&FileAttributes.ReparsePoint)!=0)
                                throw new IOException("Unexpected link in target");
                            if(string.Equals(parent.FullName,target,StringComparison.OrdinalIgnoreCase))break;
                        }
                        Directory.CreateDirectory(dir);
                        if(File.Exists(final)){
                            using(var a=File.OpenRead(staged))using(var b=File.OpenRead(final))
                                if(!System.Collections.StructuralComparisons.StructuralEqualityComparer.Equals(sha.ComputeHash(a),sha.ComputeHash(b)))
                                    throw new IOException("Existing file differs");
                        }else{File.Move(staged,final);moved.Add(final);}
                    }
                    File.WriteAllText(Path.Combine(target,Marker),Digest);
                    return files.Count;
                }catch{
                    foreach(string file in moved)File.Delete(file);
                    throw;
                }finally{
                    // Only our newly created staging directory, never the user's archive or installation.
                    if(Directory.Exists(stage))Directory.Delete(stage,true);
                }
            }
        }
    }
    internal static bool Prompt(IWin32Window owner,string target) {
        using(var dialog=new Form{Text="飞地 Enclave",ClientSize=new Size(466,300),Font=Theme.Body,
            StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
            ShowInTaskbar=false,MaximizeBox=false,MinimizeBox=false,AutoScaleMode=AutoScaleMode.Dpi}){
            dialog.AutoScaleDimensions=new SizeF(96,96);
            var title=new Label{Text="首次连接 iPhone",Location=new Point(24,22),AutoSize=true,Font=AppFonts.Create(16F)};
            var desc=new Label{Location=new Point(26,68),Size=new Size(420,100),
                Text="从原作者发布页获取下面的 ZIP，保持原样。"+Environment.NewLine+"iPhoneMirror-v1.8.5-pre4-win-x64.zip"+Environment.NewLine+Environment.NewLine+"仅导入你有权使用的组件。导入在本机完成。"};
            var link=new LinkLabel{Location=new Point(26,175),AutoSize=true,Text="打开原作者发布页 ↗"};
            var cancel=new Button{Text="取消",Bounds=new Rectangle(26,222,116,48),DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat};
            var choose=new Button{Text="选择 ZIP 并导入",Bounds=new Rectangle(158,222,280,48),FlatStyle=FlatStyle.Flat};
            dialog.Controls.AddRange(new Control[]{title,desc,link,cancel,choose});
            dialog.AcceptButton=choose;dialog.CancelButton=cancel;
            Theme.Apply(dialog);choose.BackColor=Theme.Accent;choose.ForeColor=Theme.Surface;
            bool busy=false;
            dialog.FormClosing+=(s,e)=>{if(busy)e.Cancel=true;};
            link.LinkClicked+=(s,e)=>{
                try{Process.Start(new ProcessStartInfo(Release){UseShellExecute=true});}
                catch(Exception){MessageBox.Show(dialog,Release,"原作者发布页");}
            };
            choose.Click+=async (s,e)=>{
                if(busy)return;
                using(var picker=new OpenFileDialog{Filter="iPhoneMirror ZIP|*.zip",Title="选择原始 ZIP",RestoreDirectory=true}){
                    if(picker.ShowDialog(dialog)!=DialogResult.OK)return;
                    var path=picker.FileName;
                    busy=true;choose.Enabled=cancel.Enabled=link.Enabled=false;
                    choose.Text="正在校验并导入…";
                    try{
                        await Task.Run(()=>Import(path,target));
                        busy=false;dialog.DialogResult=DialogResult.OK;
                    }catch(Exception error){
                        busy=false;choose.Enabled=cancel.Enabled=link.Enabled=true;choose.Text="重新选择";
                        desc.Text=error is InvalidDataException?error.Message:"无法导入。请检查磁盘空间和安装目录，保留原始 ZIP 后重试。";
                    }
                }
            };
            try{return dialog.ShowDialog(owner)==DialogResult.OK && Ready(target);}
            finally{title.Font.Dispose();}
        }
    }
}
#endif
