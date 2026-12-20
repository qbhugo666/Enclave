using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

static class NavigationIntegrationTests {
    const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    public static void Run() {
        string directory=Path.Combine(Path.GetTempPath(),"Enclave-nav-"+Guid.NewGuid().ToString("N"));
        var wire=new ScrcpyControlSessionTests.FakeDuplex();
        using(var control=new ScrcpyControlSession(t=>Task.FromResult(new ScrcpyControlSession.Channel(wire)),500))
        using(var host=new MainWindow(directory)) {
            typeof(MainWindow).GetField("connected",Private).SetValue(host,true);
            typeof(MainWindow).GetProperty("SessionTargetBound",Private).SetValue(host,true,null);
            typeof(MainWindow).GetField("phoneControl",Private).SetValue(host,control);
            typeof(MainWindow).GetField("interactionCancel",Private).SetValue(host,new CancellationTokenSource());
            string[] names={"back","home","recent"};int[] codes={4,3,187};
            for(int i=0;i<3;i++) {
                var button=(Button)typeof(MainWindow).GetField(names[i],Private).GetValue(host);
                typeof(Button).GetMethod("OnClick",Private).Invoke(button,new object[]{EventArgs.Empty});
                var end=DateTime.UtcNow.AddSeconds(2);
                while(wire.Count<i+1&&DateTime.UtcNow<end){Application.DoEvents();Thread.Sleep(5);}
                if(wire.Count!=i+1)throw new Exception("Navigation button did not reach control channel: "+names[i]);
                byte[] packet=wire.Packet(i);
                if(packet.Length!=28||packet[1]!=0||packet[15]!=1||packet[5]!=codes[i]||packet[19]!=codes[i])throw new Exception("Wrong navigation key pair: "+names[i]);
            }
            typeof(MainWindow).GetField("connected",Private).SetValue(host,false);
            typeof(MainWindow).GetMethod("Navigate",Private).Invoke(host,new object[]{1});
            if(wire.Count!=3)throw new Exception("Disconnected navigation sent input");
            typeof(MainWindow).GetMethod("StopInteractionSession",Private).Invoke(host,null);
        }
        Console.WriteLine("PASS: actual navigation button handlers emit BACK/HOME/APP_SWITCH down+up without SDL keyboard processing; disconnected input rejected.");
        try {CheckIosButtons(directory);}
        finally {
            if(Directory.Exists(directory)){foreach(string file in Directory.GetFiles(directory))File.Delete(file);Directory.Delete(directory);}
        }
    }
    static void CheckIosButtons(string directory) {
        using(var host=new MainWindow(directory))
        using(var session=IosSession.Start(Assembly.GetExecutingAssembly().Location,ConnectionMode.Wireless,false,new IntPtr(2))) {
            var main=typeof(MainWindow);
            main.GetField("iosSession",Private).SetValue(host,session);
            var screen=(ConnectionHome)main.GetField("connectionHome",Private).GetValue(host);
            var workspace=host.EnsureIosWorkspace();
            string[] names={"back","home","recent"};
            var buttons=Array.ConvertAll(names,name=>(Button)main.GetField(name,Private).GetValue(host));
            var click=typeof(Button).GetMethod("OnClick",Private);
            Action<Button> press=button=>click.Invoke(button,new object[]{EventArgs.Empty});
            screen.ShowTransports(PhonePlatform.Ios);
            workspace.Begin(ConnectionMode.Wireless);
            workspace.Accept("STREAM 100 200");
            foreach(var button in buttons)press(button); // Before the engine acknowledges touch.
            workspace.Accept("TOUCH_CONTROL 1 1");
            foreach(var button in buttons){
                if(!button.Enabled)throw new Exception("Ready iPhone navigation button is disabled");
                press(button);
            }
            main.GetMethod("BuildMenu",Private).Invoke(host,null);
            var menu=(ContextMenuStrip)main.GetField("menu",Private).GetValue(host);
            foreach(ToolStripItem item in menu.Items)
                if(item.Text.Contains("iPhone")||item.Text=="画质"||item.Text=="同步剪贴板"||item.Text.StartsWith("连接方式"))
                    throw new Exception("An obsolete iPhone setting is still in the primary menu");
            workspace.ShowPairing();
            workspace.Accept("CONTROL 1");
            if(buttons[0].Enabled||!buttons[1].Enabled||!buttons[2].Enabled)
                throw new Exception("Bluetooth navigation must keep Home and Recent without claiming precise back support");
            press(buttons[0]);
            workspace.End();
            workspace.Begin(ConnectionMode.Wireless);workspace.Accept("DIRECT_OFFER saved");
            foreach(var button in buttons)press(button);
            workspace.Accept("DIRECT_STREAM 1 100 200");
            foreach(var button in buttons)press(button);
            workspace.Accept("TOUCH_ERROR 1 "+Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("断流"))+" retry");
            foreach(var button in buttons)press(button);
            workspace.End();
            foreach(var button in buttons)press(button); // A closed control channel must not emit.
            session.Send("BARRIER");
            var input=new List<string>();
            bool drained=false;
            var end=DateTime.UtcNow.AddSeconds(4);
            while(DateTime.UtcNow<end) {
                string line;
                if(!session.TryRead(out line)){Thread.Sleep(10);continue;}
                if(line=="INPUT BARRIER"){drained=true;break;}
                if(line=="INPUT BACK"||line=="INPUT HOME"||line=="INPUT RECENT")input.Add(line);
            }
            if(!drained||string.Join(",",input.ToArray())!="INPUT BACK,INPUT HOME,INPUT RECENT,INPUT BACK,INPUT HOME,INPUT RECENT")
                throw new Exception("Expected exactly three commands per active iPhone route: "+string.Join(",",input.ToArray()));
            main.GetField("iosSession",Private).SetValue(host,null);
            session.Stop();
            while(!session.Exited&&DateTime.UtcNow<end)Thread.Sleep(10);
            if(!session.Exited)throw new Exception("iPhone navigation fixture did not stop");
        }
        Console.WriteLine("PASS: actual iPhone bottom navigation buttons route to BACK/HOME/RECENT only while ready.");
    }
}
