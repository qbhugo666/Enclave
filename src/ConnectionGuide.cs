using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class ConnectionGuide : Form {
    const int UseImmersiveDarkMode=20;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);

    readonly RadioButton android=Choice("GuideAndroid","Android"),iphone=Choice("GuideIphone","iPhone");
    readonly RadioButton usb=Choice("GuideUsb","有线"),wireless=Choice("GuideWireless","无线");
    readonly ComboBox brand=new ComboBox {
        Name="GuideBrand",AccessibleName="手机品牌",DropDownStyle=ComboBoxStyle.DropDownList,
        FlatStyle=FlatStyle.Flat,Dock=DockStyle.Fill,Margin=Padding.Empty
    };
    readonly TableLayoutPanel brandRow=new TableLayoutPanel();
    readonly RichTextBox steps=new RichTextBox {
        Name="GuideSteps",AccessibleName="连接步骤",ReadOnly=true,DetectUrls=false,WordWrap=true,
        ScrollBars=RichTextBoxScrollBars.Vertical,BorderStyle=BorderStyle.None,Dock=DockStyle.Fill
    };
    readonly Font stepTitle=AppFonts.Create(12F);
    readonly LinkLabel brandSource=Source("GuideBrandSource","品牌说明"),
        androidSource=Source("GuideAndroidSource","无线配对"),
        appleSource=Source("GuideAppleSource","屏幕镜像"),
        trustSource=Source("GuideTrustSource","信任电脑"),
        developerSource=Source("GuideDeveloperSource","开发者模式");

    public ConnectionGuide(Rectangle workArea,PhonePlatform platform,ConnectionMode mode) {
        Text=AccessibleName="使用教程";
        ShowInTaskbar=ShowIcon=false;MinimizeBox=MaximizeBox=false;
        StartPosition=FormStartPosition.CenterParent;
        AutoScaleMode=AutoScaleMode.None;
        Font=Theme.Body;
        var available=new Size(Math.Max(1,workArea.Width-UiMetrics.Px(24)),Math.Max(1,workArea.Height-UiMetrics.Px(24)));
        MinimumSize=new Size(Math.Min(available.Width,UiMetrics.Px(410)),Math.Min(available.Height,UiMetrics.Px(350)));
        Size=new Size(Math.Min(available.Width,UiMetrics.Px(580)),Math.Min(available.Height,UiMetrics.Px(565)));

        var layout=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=1,RowCount=4,Padding=new Padding(UiMetrics.Px(20))};
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute,UiMetrics.Px(48)));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        var transports=Pair("连接方式",usb,wireless);
        transports.Margin=new Padding(UiMetrics.Px(12),0,0,0);
        var selectors=Pair("连接选项",Pair("手机系统",android,iphone),transports);
        selectors.Margin=new Padding(0,0,0,UiMetrics.Px(10));
        layout.Controls.Add(selectors,0,0);

        brandRow.Dock=DockStyle.Fill;brandRow.AutoSize=true;brandRow.ColumnCount=2;
        brandRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        brandRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        brandRow.Margin=new Padding(0,0,0,UiMetrics.Px(10));
        var brandLabel=new Label {Text="手机品牌",AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(0,0,UiMetrics.Px(12),0)};
        brandRow.Controls.Add(brandLabel,0,0);
        brandRow.Controls.Add(brand,1,0);
        foreach(var item in brands)brand.Items.Add(item.Name);
        brand.SelectedIndex=0;
        layout.Controls.Add(brandRow,0,1);

        var reading=new Panel {Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(UiMetrics.Px(16),UiMetrics.Px(14),UiMetrics.Px(12),UiMetrics.Px(12))};
        reading.Controls.Add(steps);layout.Controls.Add(reading,0,2);

        var footer=new TableLayoutPanel {Dock=DockStyle.Fill,ColumnCount=2,AutoSize=true,Margin=new Padding(0,UiMetrics.Px(10),0,0)};
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var links=new FlowLayoutPanel {Dock=DockStyle.Fill,AutoSize=true,WrapContents=false,Margin=Padding.Empty,AccessibleName="官方说明"};
        links.Controls.AddRange(new Control[]{brandSource,androidSource,appleSource,trustSource,developerSource});
        var close=new Button {
            Text="关闭",Name="GuideClose",DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
            Size=new Size(UiMetrics.Px(72),UiMetrics.Px(34)),Anchor=AnchorStyles.Bottom|AnchorStyles.Right,Margin=Padding.Empty
        };
        footer.Controls.Add(links,0,0);footer.Controls.Add(close,1,0);
        layout.Controls.Add(footer,0,3);Controls.Add(layout);CancelButton=close;
        Theme.Apply(this);
        steps.BackColor=reading.BackColor=brand.BackColor=Theme.Card;
        close.FlatAppearance.BorderColor=Theme.Border;close.BackColor=Theme.Card;
        brandLabel.ForeColor=Theme.Muted;
        trustSource.LinkClicked+=(s,e)=>OpenSource("https://support.apple.com/zh-cn/109054");
        developerSource.LinkClicked+=(s,e)=>OpenSource("https://developer.apple.com/documentation/xcode/enabling-developer-mode-on-a-device");
        appleSource.LinkClicked+=(s,e)=>OpenSource("https://support.apple.com/zh-cn/102661");
        androidSource.LinkClicked+=(s,e)=>OpenSource(AndroidSource);
        brandSource.LinkClicked+=(s,e)=>OpenSource(brands[brand.SelectedIndex].Url);

        (platform==PhonePlatform.Ios?iphone:android).Checked=true;
        (mode==ConnectionMode.Wireless?wireless:usb).Checked=true;
        foreach(var choice in new[]{android,iphone,usb,wireless})choice.CheckedChanged+=(s,e)=>{
            StyleChoice((RadioButton)s);
            if(((RadioButton)s).Checked)RefreshSteps();
        };
        brand.SelectedIndexChanged+=(s,e)=>RefreshSteps();
        foreach(var choice in new[]{android,iphone,usb,wireless})StyleChoice(choice);
        RefreshSteps();
        ActiveControl=platform==PhonePlatform.Ios?iphone:android;
    }

    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        if(Theme.Dark){int enabled=1;DwmSetWindowAttribute(Handle,UseImmersiveDarkMode,ref enabled,sizeof(int));}
    }

    static RadioButton Choice(string name,string text) {
        var choice=new RadioButton {
            Name=name,Text=text,Appearance=Appearance.Button,TextAlign=ContentAlignment.MiddleCenter,
            Dock=DockStyle.Fill,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,Margin=new Padding(0,0,UiMetrics.Px(4),0)
        };
        choice.FlatAppearance.CheckedBackColor=Theme.Hover;
        choice.FlatAppearance.MouseOverBackColor=Theme.Hover;
        choice.FlatAppearance.MouseDownBackColor=Theme.Hover;
        return choice;
    }
    static TableLayoutPanel Pair(string name,Control first,Control second) {
        var panel=new TableLayoutPanel {AccessibleName=name,AccessibleRole=AccessibleRole.Grouping,Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=Padding.Empty};
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        panel.Controls.Add(first,0,0);panel.Controls.Add(second,1,0);
        return panel;
    }
    static void StyleChoice(RadioButton choice) {
        choice.BackColor=choice.Checked?Theme.Hover:Theme.Card;
        choice.FlatAppearance.BorderColor=choice.Checked?Theme.Accent:Theme.Border;
    }
    static LinkLabel Source(string name,string text) {
        return new LinkLabel {Name=name,Text=text,AutoSize=true,LinkBehavior=LinkBehavior.HoverUnderline,
            Margin=new Padding(0,UiMetrics.Px(8),UiMetrics.Px(12),UiMetrics.Px(4))};
    }
    void OpenSource(string url) {
        try {using(var opened=Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}}
        catch(Win32Exception){MessageBox.Show(this,"请先在 Windows 设置默认浏览器。","无法打开官方说明");}
    }

    void RefreshSteps() {
        bool ios=iphone.Checked,overWifi=wireless.Checked;
        brandRow.Visible=brandSource.Visible=!ios;
        androidSource.Visible=!ios&&overWifi;
        appleSource.Visible=ios&&overWifi;
        trustSource.Visible=developerSource.Visible=ios;
        steps.Clear();
        if(ios)WriteIphoneSteps(overWifi);else WriteAndroidSteps(overWifi);
        steps.Select(0,0);steps.ScrollToCaret();
    }

    void Step(int number,string title,string detail) {
        steps.SelectionFont=stepTitle;steps.SelectionColor=Theme.Text;
        steps.AppendText(number.ToString()+"   "+title+"\n");
        steps.SelectionFont=Theme.Body;steps.SelectionColor=Theme.Muted;
        steps.AppendText(detail+"\n\n");
    }

    void WriteAndroidSteps(bool overWifi) {
        var selected=brands[brand.SelectedIndex];
        Step(1,"打开开发者选项",selected.Enable);
        if(overWifi) {
            Step(2,"打开无线调试",selected.Location+"。让手机和电脑连到同一网络。手机打开「无线调试」，点「使用配对码配对设备」。");
            Step(3,"输入六位码","飞地选「Android → 无线连接」，填入手机上的六位码，点「连接」。配对完成前，让手机的配对窗口保持打开。");
            Step(4,"找不到无线调试？","六位码配对通常需要 Android 11 或更新版本。可以先按「有线」教程开启 USB 调试并插线，再到飞地无线页点「用数据线设置」。");
        } else {
            Step(2,"打开 USB 调试",selected.Location+"，打开「USB 调试」。");
            Step(3,"插线并点允许","用能传数据的线接上自己的电脑，解锁手机。在手机弹出的「允许 USB 调试吗？」里点「允许」。");
            Step(4,"在飞地连接","选择「Android → 有线连接」。如果授权提示这时才弹出，在手机上确认即可。");
        }
        if(selected.TouchHelp.Length>0)Step(5,"有画面，点不动？",selected.TouchHelp);
    }

    void WriteIphoneSteps(bool overWifi) {
        if(overWifi) {
            Step(1,"准备无线连接","手机与电脑连到同一网络。在飞地选「iPhone / iPad → 无线连接」。");
            Step(2,"第一次用数据线设置","选「用数据线设置」，插线、解锁并选中自己的 iPhone。若有「信任此电脑」提示，点「信任」并在手机上输入密码。以前已确认过的手机会先尝试直连。");
            Step(3,"按提示开启开发者模式",DeveloperMode);
            Step(4,"下次一键连接","拔线后，保持竖屏并与电脑同网。点「无线连接」会尝试唤醒已锁定的 iPhone。仅在看清手机密码界面时用键盘输入，没画面请在手机上解锁。解锁后自动尝试接入镜像。");
            Step(5,"需要手动接管时","操作画面即可接手。在「屏幕镜像」里选择飞地提示的 Enclave 名称。没看到按钮时，可将它放回控制中心第一页。未接入镜像时可用预览，声音留在手机。");
            Step(6,"直连失败时","选「屏幕镜像」，在 iPhone 控制中心打开「屏幕镜像」，选「Enclave iOS」。若提示确认触控，选「用数据线设置」。");
        } else {
            Step(1,"插线并解锁","用能传数据的线连接 iPhone。在飞地选「iPhone / iPad → 有线连接」，选你的设备。");
            Step(2,"完成首次确认","iPhone 弹出「信任此电脑」时，点「信任」并按提示输入锁屏密码。飞地会准备有线画面组件。若 Windows 请求管理员确认，请允许。提示重插时，重新插线再连接。");
            Step(3,"按提示开启开发者模式","出画后，飞地会自动尝试精准触控。"+DeveloperMode);
            Step(4,"USB 画面打不开？","照飞地提示完成 USB 采集驱动准备。仍连不上时，可换一根能传数据的线或换 USB 接口，再重试或导出诊断。");
        }
    }

    protected override void Dispose(bool disposing) {
        base.Dispose(disposing);
        if(disposing)stepTitle.Dispose();
    }

    const string DeveloperMode="如果飞地提示需要开启，在 iPhone 打开「设置 → 隐私与安全性 → 开发者模式」。打开后重启，解锁手机，再按提示点「打开」并输入密码。找不到开关时，先保持插线，在飞地选中这台 iPhone 并完成信任。";
    const string AndroidSource="https://developer.android.com/studio/debug/dev-options";
    sealed class Brand {
        public readonly string Name,Enable,Location,Url,TouchHelp;
        public Brand(string name,string enable,string location,string url,string touchHelp=""){Name=name;Enable=enable;Location=location;Url=url;TouchHelp=touchHelp;}
    }
    static readonly Brand[] brands={
        new Brand("其他 Android","在手机设置里搜索「版本号」或「软件版本号」，连续点 7 次，直到看到已开启开发者模式的提示。","回到设置，搜索并打开「开发者选项」",AndroidSource),
        new Brand("OPPO","打开「设置 → 关于本机 → 版本信息」，连续点「版本号」7 次。旧版可能显示为「关于手机」或「内部版本号」。","打开「设置 → 系统与更新 → 开发者选项」。较旧的 ColorOS 可到「其他设置」或「系统设置」里找","https://support.oppo.com/au/answer/?aid=neu9332"),
        new Brand("vivo / iQOO","在「设置」顶部搜索「软件版本号」，连续点 7 次。找不到时，在「关于手机 → 版本信息」里找同名条目。","打开「设置 → 系统管理 → 开发者选项」。部分版本叫「系统管理与升级」","https://bbs.vivo.com.cn/newbbs/thread/32215628?show_title=1"),
        new Brand("小米 / Redmi","打开「设置 → 关于手机」，连续点「OS 版本」7 次。旧版可在「全部参数与信息」中点「MIUI 版本」。","打开「设置 → 更多设置 → 开发者选项」","https://www.mi.com/global/support/faq/details/KA-07878/",
            "部分机型还有一个「USB 调试（安全设置）」开关。看得到这个开关时，可以打开，再重启手机后连接。"),
        new Brand("三星 Galaxy","打开「设置 → 关于手机 → 软件信息」，连续点「版本号」7 次。按提示输入手机密码。","回到「设置」，滑到底部打开「开发者选项」","https://www.samsung.com/uk/support/mobile-devices/how-do-i-turn-on-the-developer-options-menu-on-my-samsung-galaxy-device/"),
        new Brand("荣耀","打开「设置 → 关于手机」，连续点「版本号」7 次。","打开「设置 → 系统和更新 → 开发人员选项」","https://www.honor.com/cn/support/content/zh-cn15840993/"),
        new Brand("Google Pixel","打开「设置 → 关于手机」，连续点「版本号」7 次。","打开「设置 → 系统 → 开发者选项」",AndroidSource)
    };
}
