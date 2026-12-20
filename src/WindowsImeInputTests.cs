using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows.Forms;

static class WindowsImeInputTests {
    public static void Run() {
        var anchorGuard=new ImeAnchorGuard();int anchorCalls=0;
        Action<int> notify=null;notify=kind=>{if(WindowsImeInput.NeedsAnchorUpdate(kind))anchorGuard.Run(()=>{anchorCalls++;notify(9);notify(11);notify(5);});};
        notify(5);notify(9);notify(11);Assert(anchorCalls==1,"Synchronous/native position notifications recursively updated the IME anchor");
        notify(3);Assert(anchorCalls==2,"A later candidate update was incorrectly suppressed");
        try{anchorGuard.Run(()=>{throw new InvalidOperationException("Synthetic native callback failure");});}catch(InvalidOperationException){}
        anchorGuard.Run(()=>anchorCalls++);Assert(anchorCalls==3,"IME anchor guard did not release after failure");
        var output=new List<string>();var state=new ImeCommitState();state.Committed+=output.Add;
        state.BeginComposition();state.DirectText("nihao");Assert(output.Count==0,"Pre-edit text escaped");
        state.CommitComposition("你好");Assert(output.Count==1&&output[0]=="你好","Confirmed IME text was not committed once");
        Assert(state.ConsumeNativeEcho('你')&&state.ConsumeNativeEcho('好')&&!state.ConsumeNativeEcho('x'),"Native IME echo was not consumed exactly once");
        state.EndComposition();state.BeginComposition();state.DirectText("cancelled");state.EndComposition();Assert(output.Count==1,"Cancelled pre-edit escaped");
        state.BeginComposition();state.CommitComposition("你好");state.CommitComposition("你好");state.EndComposition();Assert(output.Count==3,"Consecutive identical confirmations were incorrectly de-duplicated");
        state.NewPhysicalKey();Assert(!state.ConsumeNativeEcho('你'),"New physical input was swallowed as old echo");
        state.DirectText("😀");Assert(output[3]=="😀","Non-BMP commit was corrupted");
        state.DirectText("\uD83D");Assert(output.Count==4,"Unpaired surrogate escaped");state.DirectText("\uDE03");Assert(output.Count==5&&output[4]=="😃","Split UTF-16 character was corrupted");
        state.NewExplicitText();state.DirectText("语音输入\n第二行");Assert(output[5]=="语音输入\n第二行","Explicit Unicode/multiline text changed");
        state.Reset();state.DirectText("a");Assert(output[6]=="a","Reset kept stale composition state");
        Assert(WindowsImeInput.IsLocalShortcut(Keys.Alt|Keys.F4,false)&&WindowsImeInput.IsLocalShortcut(Keys.Alt|Keys.Tab,false)&&WindowsImeInput.IsLocalShortcut(Keys.L,true)&&WindowsImeInput.IsLocalShortcut(Keys.Control|Keys.Space,false),"Local Windows/IME shortcuts were captured");
        Assert(!WindowsImeInput.IsLocalShortcut(Keys.Control|Keys.C,false)&&WindowsImeInput.IsEditingKey(Keys.Back)&&WindowsImeInput.IsEditingKey(Keys.Enter),"Remote editing shortcuts are missing");
        using(var control=new WindowsImeInput()) {
            var text=new List<string>();var keys=new List<WindowsImeKey>();control.CommittedText+=text.Add;control.ControlKey+=keys.Add;control.CreateControl();
            control.Text="电脑中文 😀";Assert(text.Count==1&&text[0]=="电脑中文 😀"&&control.TextLength==0,"TextBox Unicode commit was duplicated or retained");
            MethodInfo down=typeof(WindowsImeInput).GetMethod("OnKeyDown",BindingFlags.Instance|BindingFlags.NonPublic),up=typeof(WindowsImeInput).GetMethod("OnKeyUp",BindingFlags.Instance|BindingFlags.NonPublic);
            down.Invoke(control,new object[]{new KeyEventArgs(Keys.Back)});up.Invoke(control,new object[]{new KeyEventArgs(Keys.Back)});
            Assert(keys.Count==2&&keys[0].Down&&!keys[1].Down,"Editing key down/up lost");
            var privateState=(ImeCommitState)typeof(WindowsImeInput).GetField("input",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(control);
            privateState.BeginComposition();down.Invoke(control,new object[]{new KeyEventArgs(Keys.Enter)});privateState.CommitComposition("字");privateState.EndComposition();up.Invoke(control,new object[]{new KeyEventArgs(Keys.Enter)});
            Assert(keys.Count==2&&text[text.Count-1]=="字","IME confirmation Enter leaked to the phone");
            down.Invoke(control,new object[]{new KeyEventArgs(Keys.Control|Keys.C)});
            typeof(WindowsImeInput).GetMethod("OnLostFocus",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(control,new object[]{EventArgs.Empty});
            Assert(keys.Count==4&&keys[2].KeyCode==Keys.C&&keys[2].Modifiers==Keys.Control&&keys[2].Down&&!keys[3].Down,"Focus loss did not release only forwarded keys");
            var command=typeof(WindowsImeInput).GetMethod("ProcessCmdKey",BindingFlags.Instance|BindingFlags.NonPublic);var message=Message.Create(control.Handle,0x100,new IntPtr((int)Keys.V),IntPtr.Zero);
            bool handled=(bool)command.Invoke(control,new object[]{message,Keys.Control|Keys.V});
            Assert(handled&&keys.Count==5&&keys[4].KeyCode==Keys.V&&keys[4].Down,"TextBox command preprocessing swallowed remote paste");
            up.Invoke(control,new object[]{new KeyEventArgs(Keys.Control|Keys.V)});Assert(keys.Count==6&&!keys[5].Down,"Preprocessed shortcut key-up lost");
            int beforeCancel=text.Count;privateState.BeginComposition();control.Text="尚未确认";
            Assert(text.Count==beforeCancel,"Pending edit text escaped before cancellation");
            control.CancelComposition();Assert(!control.IsComposing&&control.TextLength==0&&text.Count==beforeCancel,"Phone-field click cancellation submitted pending text");
            control.Text="新输入";Assert(text.Count==beforeCancel+1&&text[text.Count-1]=="新输入","Cancelled composition blocked the next explicit input");
            int beforeFieldChange=text.Count;privateState.DirectText("\uD83D");control.CancelComposition();privateState.DirectText("\uDE03");Assert(text.Count==beforeFieldChange,"A split Unicode character leaked across phone-field changes");
        }
        Console.WriteLine("PASS: Windows IME confirmed-only text, native echo, cancellation, Unicode, local shortcuts and key-release policy.");
    }
    static void Assert(bool value,string message){if(!value)throw new Exception(message);}
}
