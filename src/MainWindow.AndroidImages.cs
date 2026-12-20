using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class MainWindow {
    AndroidImageLink imageLink;
    Task imageListener,photoWork;
    Func<bool> photoInputActive;
    Func<Point,string> photoDestination=PhotoDesktop.DirectoryAt;
    internal Func<string> ImageDirectory=()=>Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    bool imageConnected,edgeVisible,nativeLift,edgeRequested;
    readonly System.Diagnostics.Stopwatch released=new System.Diagnostics.Stopwatch();
    PhotoLift nativeCursor;
    void StartImages(){
        if(!SessionTargetBound||interactionCancel==null||imageLink!=null)return;
        int generation=interactionGeneration;
        var token=interactionCancel.Token;
        AndroidImageLink source=null;
        source=new AndroidImageLink(Path.Combine(core,"adb.exe"),activeTarget,token,message=>{
            if(token.IsCancellationRequested||!IsHandleCreated||IsDisposed)return;
            try{BeginInvoke(new Action(()=>{
                if(source==imageLink&&generation==interactionGeneration&&!token.IsCancellationRequested)
                    ImageEvent(message,source,token);
            }));}catch(InvalidOperationException){}
        });
        imageLink=source;
        imageListener=Task.Run(()=>source.Listen());
    }
    void EndLift(){
        nativeLift=false;
        released.Reset();
        if(nativeCursor!=null){nativeCursor.Dispose();nativeCursor=null;}
    }
    void StopImages(){
        imageConnected=false;edgeVisible=edgeRequested=false;imageLink=null;
        TrackExit(imageListener);imageListener=null;
        EndLift();
    }
    void ToggleImageEdge(){
        if(!imageConnected){
            edgeRequested=true;
            StartImages();
            ShowActivity("正在连接手机端「飞地」…",2);return;
        }
        TrackExit(SetImageEdge(imageLink,!edgeVisible));
    }
    async Task SetImageEdge(AndroidImageLink source,bool show){
        try{
            await Task.Run(()=>source.SetTarget(show));
            if(show)await Task.Delay(850);
        }catch(OperationCanceledException){return;}
        catch(Exception e){Append("PHONE_IMAGE=edge_error TYPE="+e.GetType().Name);}
        if(!closing&&!stopping&&imageLink==source&&edgeVisible!=show)
            ShowActivity("未能切换拖图，请用分享 → 飞地",3);
    }
    // Preserve the Android drag until UP. Never send the phone coordinates
    // from an unrelated window. Only a real desktop release can request bytes.
    Point MapNativeDrop(Point p,bool release){
        if(!nativeLift||!edgeVisible||!photoInputActive()||video.ClientRectangle.Contains(p))return p;
        if(release){
            if(string.IsNullOrEmpty(photoDestination(video.PointToScreen(p)))){EndLift();return p;}
            released.Restart();
        }
        return new Point((int)(video.Width*.98),video.Height/2);
    }
    void ImageEvent(string message,AndroidImageLink source,CancellationToken token){
        switch(message){
            case "FEIDI1":
                imageConnected=true;Append("PHONE_IMAGE=ready");
                if(edgeRequested){edgeRequested=false;ToggleImageEdge();}
                return;
            case "OFF":
                if(edgeRequested)ShowActivity("请先在手机安装「飞地」",3);
                StopImages();return;
            case "EDGE":
                edgeVisible=true;EndLift();
                ShowActivity("拖到桌面 · 不支持时用分享 → 飞地",2,4);
                Append("PHONE_IMAGE=edge");return;
            case "HIDE":edgeVisible=false;EndLift();return;
            case "LIFT":
                EndLift();
                if(edgeVisible&&video.PrimaryDrag&&photoInputActive()){
                    nativeLift=true;nativeCursor=new PhotoLift(video,null);
                    Append("PHONE_IMAGE=lift");
                }
                return;
            case "END":EndLift();return;
            case "ONE":ShowActivity("请只拖一张图片",3);return;
            case "DENIED":case "UNREADABLE":
                ShowActivity("未收到文件，请用分享 → 飞地",3);
                Append("PHONE_IMAGE="+message);return;
        }
        bool drag=message.StartsWith("DROP ",StringComparison.Ordinal);
        string id=message.Substring(drag?5:6);
        bool allowed=!drag||(nativeLift&&edgeVisible&&photoInputActive()&&released.IsRunning&&released.ElapsedMilliseconds<=3000);
        released.Reset();
        if(!allowed||closing||!connected||!SessionTargetBound||asleep||stopping||transferBusy||
           (photoWork!=null&&!photoWork.IsCompleted)){
            TrackExit(Task.Run(()=>source.Decline(id)));return;
        }
        string dir=ImageDirectory();
        photoWork=AcceptImage(source,id,dir,drag,token);
        TrackExit(photoWork);
    }
    async Task AcceptImage(AndroidImageLink source,string id,string dir,bool drag,CancellationToken token){
        ShowActivity("正在接收图片…",3,0);
        bool ok=false;
        try{await Task.Run(()=>source.Take(id,dir),token);ok=true;}
        catch(OperationCanceledException){}
        catch(Exception e){Append("PHONE_IMAGE=error TYPE="+e.GetType().Name);}
        if(token.IsCancellationRequested||closing)return;
        Append("PHONE_IMAGE="+(drag?"drop":"share")+" RESULT="+(ok?"saved":"failed"));
        ShowActivity(ok?"已保存到电脑桌面":"未保存，请重新分享一张本地图片",3);
    }
}
