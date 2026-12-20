using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;

static class EdgeGeometryTests {
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run(MainWindow host) {
        var field=typeof(MainWindow).GetField("edgeChrome",Fields);
        var corners=typeof(MainWindow).GetField("phoneCorners",Fields);
        var title=(Panel)typeof(MainWindow).GetField("titleBar",Fields).GetValue(host);
        var navigation=(TableLayoutPanel)typeof(MainWindow).GetField("nav",Fields).GetValue(host);
        var video=(Panel)typeof(MainWindow).GetField("video",Fields).GetValue(host);
        var badge=(Label)typeof(MainWindow).GetField("fpsBadge",Fields).GetValue(host);
        var prefs=(Preferences)typeof(MainWindow).GetField("prefs",Fields).GetValue(host);
        using(var chrome=new EdgeChrome(host,title,navigation,()=>false,()=>!prefs.HideNavigation)) {
            field.SetValue(host,chrome);
            try {
                Rectangle phone=chrome.PhoneBounds;chrome.SetExpansion(1);
                var ring=(Form)typeof(EdgeChrome).GetField("edge",Fields).GetValue(chrome);
                if(host.Height!=phone.Height+chrome.ReservedHeight || host.Top!=phone.Top-EdgeChrome.TopExtent || chrome.PhoneBounds!=phone)
                    throw new Exception("Reserved space moved or resized the phone viewport");
                if(title.Parent!=host || navigation.Parent!=host)throw new Exception("Visible controls are not in the host window");
                CheckRing(host,chrome,ring);
                var outer=host.Region;var edgeClip=ring.Region;chrome.Layout();
                if(!ReferenceEquals(outer,host.Region) || !ReferenceEquals(edgeClip,ring.Region))
                    throw new Exception("Unchanged layout recreated clipping regions");
                chrome.UpdateShape();
                if(ReferenceEquals(outer,host.Region))throw new Exception("Shape update did not invalidate the outline cache");
                if(badge.Top-video.Top<phone.Height*0.07 || badge.Width>74 || badge.Font.SizeInPoints>8 || badge.ForeColor!=Theme.Muted)
                    throw new Exception("FPS badge is not below the status bar with subtle styling");

                var profile=new PhoneCorners {Width=phone.Width,Height=phone.Height};
                for(int i=0;i<4;i++)profile.Radii[i]=60;
                corners.SetValue(host,profile);chrome.UpdateShape();

                ChromePaintingTests.Run(host,chrome,ring,title,video);
                UiRefinementTests.Run(host,chrome);

                int moves=0,resizes=0,videoMoves=0;
                EventHandler move=(s,e)=>moves++,resize=(s,e)=>resizes++,videoMove=(s,e)=>videoMoves++;
                host.LocationChanged+=move;host.SizeChanged+=resize;video.LocationChanged+=videoMove;
                Rectangle bounds=host.Bounds,viewport=video.Bounds;
                try {
                    for(int cycle=0;cycle<5;cycle++) {
                        for(int i=100;i>=0;i--){chrome.SetExpansion(i/100.0);CheckFixed(host,chrome,video,bounds,viewport,phone);}
                        for(int i=0;i<=100;i++){chrome.SetExpansion(i/100.0);CheckFixed(host,chrome,video,bounds,viewport,phone);}
                    }
                } finally {host.LocationChanged-=move;host.SizeChanged-=resize;video.LocationChanged-=videoMove;}
                if(moves!=0 || resizes!=0 || videoMoves!=0)
                    throw new Exception("Reveal animation still moves/resizes native windows");
                Console.WriteLine("PASS: 1010 reveal frames: host moves=0, host resizes=0, video moves=0.");

                // Neither the visible phone pixels nor its corner mask may change during reveal.
                foreach(double progress in new[]{0.0,0.25,0.5,0.75,1.0}) {
                    chrome.SetExpansion(progress);Rectangle visible=chrome.VisibleBounds;
                    CheckPhonePixels(host,video);
                    if(video.Region.IsVisible(12,1))throw new Exception("Reveal exposed the phone's hidden corner pixels");
                    CheckRing(host,chrome,ring);
                }
                corners.SetValue(host,null);chrome.UpdateShape();

                host.Location=new Point(host.Left+12,host.Top+8);
                if(ring.Bounds!=host.Bounds || chrome.PhoneBounds.Top!=host.Top+EdgeChrome.TopExtent)
                    throw new Exception("Move did not preserve a single host geometry");
                Rectangle expanded=host.Bounds;
                int cases=0;
                for(int hidden=0;hidden<2;hidden++)foreach(double expansion in new[]{0.0,0.5,1.0}) {
                    prefs.HideNavigation=hidden==1;chrome.SetExpansion(expansion);
                    foreach(int hit in new[]{10,11,12,13,14,15,16,17}) {
                        host.ResizeFromEdge(hit,new Rectangle(expanded.Left,expanded.Top,expanded.Width+20,expanded.Height+30));
                        if(Math.Abs((double)chrome.PhoneBounds.Width/chrome.PhoneBounds.Height-prefs.Aspect)>0.01)
                            throw new Exception("Phone aspect changed during visible-edge resize: "+hit);
                        CheckRing(host,chrome,ring);host.Bounds=expanded;cases++;
                    }
                }
                prefs.HideNavigation=false;
                chrome.SetExpansion(0);long now=10000;
                Point near=new Point(chrome.PhoneBounds.Left+host.Width/2,chrome.PhoneBounds.Top+3);
                for(int i=0;i<30;i++){now+=16;chrome.Advance(now,16,near,true,false);}
                if(chrome.VisibleBounds.Top!=0)throw new Exception("Edge activation did not reveal the controls");
                prefs.HideNavigation=true;now+=16;chrome.Advance(now,16,near,true,true);
                if(chrome.VisibleBounds.Bottom!=video.Bottom)throw new Exception("Navigation hide waits for a new animation");
                prefs.HideNavigation=false;now+=16;chrome.Advance(now,16,near,true,true);
                if(chrome.VisibleBounds.Bottom!=video.Bottom+EdgeChrome.BottomExtent)throw new Exception("Navigation restore waits for a new animation");
                Point away=new Point(near.X,chrome.PhoneBounds.Top+chrome.PhoneBounds.Height/2);
                int previous=0;
                for(int i=0;i<200;i++) {
                    now+=16;chrome.Advance(now,16,away,true,false);
                    if(chrome.VisibleBounds.Top<previous)throw new Exception("Collapse reversed under a stationary pointer");
                    previous=chrome.VisibleBounds.Top;
                }
                if(chrome.VisibleBounds!=video.Bounds || host.Region.IsVisible(host.Width/2,1))
                    throw new Exception("Collapsed chrome leaves a visible/input region outside the phone");
                Console.WriteLine("PASS: invariant phone pixels/corners, full-width outer boundary, clipping cache, "+cases+" resize cases and stable hover/collapse.");
            } finally {corners.SetValue(host,null);field.SetValue(host,null);prefs.HideNavigation=false;}
        }
    }
    static void CheckFixed(MainWindow host,EdgeChrome chrome,Panel video,Rectangle bounds,Rectangle viewport,Rectangle phone) {
        if(host.Bounds!=bounds || video.Bounds!=viewport || chrome.PhoneBounds!=phone)
            throw new Exception("Animation changed window or viewport geometry");
        CheckPhonePixels(host,video);
    }
    static void CheckPhonePixels(MainWindow host,Panel video) {
        using(var expected=host.PhoneRegion(video.Size))using(var actual=host.Region.Clone())using(var graphics=host.CreateGraphics()) {
            expected.Translate(video.Left,video.Top);actual.Intersect(video.Bounds);
            using(var phoneClip=video.Region.Clone()){phoneClip.Translate(video.Left,video.Top);actual.Intersect(phoneClip);}
            actual.Xor(expected);
            if(!actual.IsEmpty(graphics))throw new Exception("Animated parent mask changes visible phone pixels");
            using(var child=video.Region.Clone()){child.Translate(video.Left,video.Top);child.Xor(expected);if(!child.IsEmpty(graphics))throw new Exception("Phone corner clip changed");}
        }
    }
    static void CheckRing(MainWindow host,EdgeChrome chrome,Form ring) {
        Rectangle visible=chrome.VisibleBounds;
        if(ring.Bounds!=host.Bounds || !ring.Region.IsVisible(visible.Width/2,visible.Top+1) || ring.Region.IsVisible(visible.Width/2,visible.Top+10))
            throw new Exception("Resize targets are not on the visible outer boundary");
        if(visible.Top!=0 && ring.Region.IsVisible(host.Width/2,1))
            throw new Exception("Invisible reserved space intercepts resize input");
    }
}
