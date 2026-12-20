using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

// Loads the delivered frontend assembly, not a replacement MainWindow.
static class IosHostSmoke {
    const BindingFlags Fields=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
    static object Field(object value,string name){return value.GetType().GetField(name,Fields).GetValue(value);}
    static bool Flag(object value,string name){return (bool)value.GetType().GetProperty(name,Fields).GetValue(value,null);}
    static void Call(object value,string method,params object[] args){value.GetType().GetMethod(method,Fields).Invoke(value,args);}
    static void Wait(Func<bool> predicate){var clock=Stopwatch.StartNew();while(!predicate()){Application.DoEvents();Thread.Sleep(20);if(clock.ElapsedMilliseconds>20000)throw new Exception("Host transition timed out");}}
    [STAThread] static int Main(string[] args) {
        try {
            var assembly=Assembly.LoadFrom(Path.Combine(args[0],"飞地Enclave.exe"));
            Type type=assembly.GetType("MainWindow"),platform=assembly.GetType("PhonePlatform");
            bool fixture=args.Length==3&&args[2]=="--direct-fixture";
            bool first=true;
            for(int run=1;run<=(fixture?6:2);run++) {
                string transport=fixture||run==2?"Wireless":"Wired";
                bool locked=run>=5;
                bool interrupt=run==6;
                if(fixture)Environment.SetEnvironmentVariable("FIXTURE_BRIDGE",locked?"auto_wait":"auto_ok");
                using(var host=(Form)Activator.CreateInstance(type,new object[]{Path.Combine(args[1],transport)})) {
                    type.GetField("root",Fields).SetValue(host,args[0]);
                    int deactivated=0;
                    host.Deactivate+=(s,e)=>deactivated++;
                    host.Opacity=0;host.ShowInTaskbar=false;host.Enabled=false;host.Show();host.Enabled=true;
                    var page=Field(host,"connectionHome");
                    Call(page,"ShowTransports",Enum.Parse(platform,"Ios"));
                    var clock=Stopwatch.StartNew();
                    ((Button)Field(page,transport)).PerformClick();
                    Wait(()=>Field(host,"iosSession")!=null);
                    object session=Field(host,"iosSession");
                    Wait(()=>(bool)session.GetType().GetProperty("Ready").GetValue(session,null));
                    Call(host,"TickIos");
                    if(!host.Visible)throw new Exception("Frontend hid itself after iOS readiness");
                    var workspace=(Control)Field(host,"iosWorkspace");
                    if(!workspace.Visible)throw new Exception("Own iOS page not visible");
                    if(Field(host,"mirror")!=null)throw new Exception("iOS started scrcpy");
                    var worker=(Process)Field(session,"process");worker.Refresh();
                    if(worker.MainWindowHandle!=IntPtr.Zero)throw new Exception("An upstream top-level window was opened");
                    if(fixture){
                        try {
                            Wait(()=>Flag(workspace,"Controlled")&&Flag(workspace,"Direct"));
                            if(!Flag(workspace,"Streaming")||!Flag(workspace,"CanGoBack"))throw new Exception("Frame/controls incomplete");
                            long frame=clock.ElapsedMilliseconds;
                            if(interrupt) {
                                Wait(()=>Field(host,"log").ToString().Contains("IOS_AUTO_STAGE wake_requested"));
                                Call(host,"OnDeactivate",EventArgs.Empty);
                                Wait(()=>Field(host,"log").ToString().Contains("IOS_AUTO_STAGE interrupted"));
                                if(Field(host,"log").ToString().Contains("IOS_AUTO_STAGE swipe"))throw new Exception("Gesture sent on lock");
                                Console.WriteLine("PASS: window deactivation before unlock interrupts automatic gestures.");
                            } else {
                                if(locked) {
                                    Wait(()=>Field(host,"log").ToString().Contains("IOS_AUTO_STAGE wake_requested"));
                                    var surface=Field(workspace,"Surface");
                                    Call(surface,"OnKeyDown",new KeyEventArgs(Keys.A));
                                    Call(surface,"OnKeyUp",new KeyEventArgs(Keys.A));
                                    Wait(()=>Field(host,"log").ToString().Contains("IOS_AUTO_STAGE unlocked"));
                                    Console.WriteLine("PASS: user wireless click, locked fixture, visible preview, keyboard event and resumed connection.");
                                }
                                var choices=(FlowLayoutPanel)Field(workspace,"choices");
                                if(first){
                                    Wait(()=>Flag(workspace,"WaitingForMirror")&&!Flag(workspace,"Controlled")&&choices.Controls.Count==1);
                                    ((Button)choices.Controls[0]).PerformClick();
                                }
                                Wait(()=>!Flag(workspace,"Direct")&&Flag(workspace,"Controlled"));
                                Console.WriteLine("PASS: delivered frontend, "+(locked?"locked then user unlocked":first?"first source confirmation":"one click, known source")+
                                    ", simulated phone. Interactive "+frame+" ms, streaming "+clock.ElapsedMilliseconds+" ms.");
                                first=false;
                            }
                        } catch {
                            Console.WriteLine("Window deactivations during the test: "+deactivated);
                            Console.WriteLine("Synthetic receiver: "+workspace.GetType().GetProperty("ReceiverName",Fields).GetValue(workspace,null));
                            foreach(var line in Field(host,"log").ToString().Split('\n'))
                                if(line.Contains("IOS_"))Console.WriteLine(line);
                            throw;
                        }
                    }

                    Call(host,"ReturnToHome");
                    Wait(()=>Field(host,"iosSession")==null);
                    if(!((Control)page).Visible||!host.Visible||workspace.Visible)throw new Exception("Return did not restore the same host");
                    host.Close();
                    Call(host,"FinishRuntime");
                    if(!fixture)Console.WriteLine("PASS: actual "+transport+" button -> actual headless engine -> same Enclave window -> return and cleanup.");
                }
            }
            return 0;
        } catch(Exception error){Console.Error.WriteLine(error);return 1;}
    }
}
