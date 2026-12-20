using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

sealed class WindowsImeKey {
    public readonly Keys KeyCode,Modifiers;
    public readonly bool Down,Repeat;
    public WindowsImeKey(Keys keyCode,Keys modifiers,bool down,bool repeat=false){KeyCode=keyCode;Modifiers=modifiers;Down=down;Repeat=repeat;}
}

// This edit must stay Visible/Enabled, behind the native video. It owns only
// keyboard focus; the video keeps its original mouse/capture implementation.
sealed class WindowsImeInput : TextBox {
    const int WmChar=0x102,WmUniChar=0x109,WmSetText=0xC,WmImeStart=0x10D,WmImeEnd=0x10E,WmImeComposition=0x10F,WmImeChar=0x286,WmImeNotify=0x282;
    const int ResultString=0x800,CompPoint=2,CandidateExclude=0x80;
    readonly ImeCommitState input=new ImeCommitState();
    readonly ImeAnchorGuard anchorUpdates=new ImeAnchorGuard();
    readonly Dictionary<Keys,Keys> held=new Dictionary<Keys,Keys>();
    readonly HashSet<Keys> compositionKeys=new HashSet<Keys>();
    bool editingBuffer,caretHidden,cancellingComposition,dropUnstartedResult;
    Point anchor=new Point(8,8);
    public event Action<string> CommittedText;
    public event Action<WindowsImeKey> ControlKey;
    public bool IsComposing {get{return input.Composing;}}
    public WindowsImeInput() {
        Multiline=true;AcceptsReturn=true;AcceptsTab=true;ShortcutsEnabled=false;
        BorderStyle=BorderStyle.None;ScrollBars=ScrollBars.None;WordWrap=false;TabStop=false;
        ImeMode=ImeMode.NoControl; // Respect the user's current Windows input mode.
        AccessibleName="手机输入";AccessibleDescription="使用电脑输入法在手机中输入";
        input.Committed+=text=>{if(cancellingComposition)return;var handler=CommittedText;if(handler!=null)handler(text);};
    }
    public void CancelComposition() {
        // A phone-field click can occur without changing this edit's focus.
        // Cancel unfinished local text before forwarding that click remotely.
        if(!input.Composing){input.NewExplicitText();ClearBuffer();return;}
        cancellingComposition=true;dropUnstartedResult=true;
        try {
            if(IsHandleCreated){IntPtr context=ImmGetContext(Handle);if(context!=IntPtr.Zero)try{ImmNotifyIME(context,0x15,4,0);}finally{ImmReleaseContext(Handle,context);}}
            input.Reset();compositionKeys.Clear();ClearBuffer();ApplyAnchor();
        } finally {cancellingComposition=false;}
    }
    public void SetCandidateAnchor(Point value) {
        anchor=new Point(Math.Max(0,Math.Min(Math.Max(0,ClientSize.Width-1),value.X)),Math.Max(0,Math.Min(Math.Max(0,ClientSize.Height-Font.Height-2),value.Y)));
        ApplyAnchor();
    }
    void ApplyAnchor() {
        if(!IsHandleCreated||!Focused)return;
        anchorUpdates.Run(ApplyNativeAnchor);
    }
    void ApplyNativeAnchor() {
        SetCaretPos(anchor.X,anchor.Y);
        if(!caretHidden)caretHidden=HideCaret(Handle);
        IntPtr context=ImmGetContext(Handle);if(context==IntPtr.Zero)return;
        try {
            var composition=new CompositionForm {Style=CompPoint,Position=new NativePoint(anchor.X,anchor.Y)};
            ImmSetCompositionWindow(context,ref composition);
            var candidate=new CandidateForm {Index=0,Style=CandidateExclude,Position=new NativePoint(anchor.X,anchor.Y+Font.Height),Area=new NativeRect {Left=anchor.X,Top=anchor.Y,Right=anchor.X+1,Bottom=anchor.Y+Font.Height+2}};
            ImmSetCandidateWindow(context,ref candidate);
        } finally {ImmReleaseContext(Handle,context);}
    }
    protected override bool IsInputKey(Keys keyData) {
        Keys key=keyData&Keys.KeyCode;
        if(IsEditingKey(key))return true;
        return base.IsInputKey(keyData);
    }
    protected override bool ProcessCmdKey(ref Message message,Keys keyData) {
        // TextBoxBase can consume Ctrl+C/X/V before OnKeyDown. Route these
        // explicitly, while leaving local Windows and IME shortcuts intact.
        if(!input.Composing && !IsLocalShortcut(keyData,WindowsModifierDown()) && ShouldForward(keyData)) {
            input.NewPhysicalKey();ForwardKey(keyData&Keys.KeyCode,keyData&Keys.Modifiers,true);return true;
        }
        return base.ProcessCmdKey(ref message,keyData);
    }
    protected override void OnKeyDown(KeyEventArgs e) {
        dropUnstartedResult=false;input.NewPhysicalKey();
        if(input.Composing||e.KeyCode==Keys.ProcessKey){compositionKeys.Add(e.KeyCode);base.OnKeyDown(e);return;}
        if(IsLocalShortcut(e.KeyData,WindowsModifierDown())){base.OnKeyDown(e);return;}
        if(ShouldForward(e.KeyData)) {
            ForwardKey(e.KeyCode,e.Modifiers,true);e.Handled=true;e.SuppressKeyPress=true;return;
        }
        base.OnKeyDown(e);
    }
    protected override void OnKeyUp(KeyEventArgs e) {
        if(compositionKeys.Remove(e.KeyCode)){base.OnKeyUp(e);return;}
        Keys modifiers;if(held.TryGetValue(e.KeyCode,out modifiers)) {
            held.Remove(e.KeyCode);var handler=ControlKey;if(handler!=null)handler(new WindowsImeKey(e.KeyCode,modifiers,false));
            e.Handled=true;e.SuppressKeyPress=true;return;
        }
        base.OnKeyUp(e);
    }
    void ForwardKey(Keys key,Keys modifiers,bool down) {
        bool repeat=held.ContainsKey(key);if(down)held[key]=modifiers;
        var handler=ControlKey;if(handler!=null)handler(new WindowsImeKey(key,modifiers,down,repeat));
    }
    protected override void OnTextChanged(EventArgs e) {
        base.OnTextChanged(e);
        if(editingBuffer||input.Composing||TextLength==0)return;
        string text=Text;ClearBuffer();input.DirectText(text);ApplyAnchor();
    }
    void ClearBuffer() {
        if(TextLength==0)return;
        bool previous=editingBuffer;editingBuffer=true;try{Clear();}finally{editingBuffer=previous;}
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);ApplyAnchor();}
    protected override void OnLostFocus(EventArgs e) {
        // Release only keys this proxy sent, never global physical key state.
        var releases=new List<WindowsImeKey>();foreach(var key in held)releases.Add(new WindowsImeKey(key.Key,key.Value,false));held.Clear();
        var handler=ControlKey;if(handler!=null)foreach(var key in releases)handler(key);
        compositionKeys.Clear();input.Reset();dropUnstartedResult=false;ClearBuffer();
        if(caretHidden&&IsHandleCreated)ShowCaret(Handle);caretHidden=false;
        base.OnLostFocus(e);
    }
    protected override void WndProc(ref Message message) {
        if(message.Msg==WmImeStart){dropUnstartedResult=false;input.BeginComposition();base.WndProc(ref message);ApplyAnchor();return;}
        if(message.Msg==WmImeComposition && (message.LParam.ToInt64()&ResultString)!=0) {
            if(dropUnstartedResult&&!input.Composing){bool saved=editingBuffer;editingBuffer=true;try{base.WndProc(ref message);}finally{editingBuffer=saved;}ClearBuffer();return;}
            string result=ReadResult();bool implicitStart=!input.Composing;
            if(implicitStart)input.BeginComposition();
            // Set the echo guard before DefWindowProc can generate WM_IME_CHAR.
            input.CommitComposition(result);
            bool previous=editingBuffer;editingBuffer=true;try{base.WndProc(ref message);}finally{editingBuffer=previous;}
            if(implicitStart){input.EndComposition();ClearBuffer();}
            ApplyAnchor();return;
        }
        if(message.Msg==WmImeEnd) {
            bool previous=editingBuffer;editingBuffer=true;try{base.WndProc(ref message);}finally{editingBuffer=previous;}
            input.EndComposition();ClearBuffer();ApplyAnchor();return;
        }
        if(message.Msg==WmImeChar || message.Msg==WmChar) {
            char value=(char)message.WParam.ToInt32();
            if(char.IsControl(value)||input.ConsumeNativeEcho(value)){message.Result=IntPtr.Zero;return;}
        }
        if(message.Msg==WmUniChar) {
            int code=message.WParam.ToInt32();if(code==0xFFFF){message.Result=new IntPtr(1);return;}
            if(code>=0&&code<=0x10FFFF&&(code<0xD800||code>0xDFFF))input.DirectText(char.ConvertFromUtf32(code));
            message.Result=IntPtr.Zero;return;
        }
        if(message.Msg==WmSetText&&!editingBuffer){dropUnstartedResult=false;input.NewExplicitText();}
        base.WndProc(ref message);
        // Position updates emit IMN_SETCANDIDATEPOS/IMN_SETCOMPOSITIONWINDOW.
        // Never answer those with another position update, even if delivered later.
        if(message.Msg==WmImeNotify&&NeedsAnchorUpdate(message.WParam.ToInt32()))ApplyAnchor();
    }
    string ReadResult() {
        IntPtr context=ImmGetContext(Handle);if(context==IntPtr.Zero)return "";
        try {int size=ImmGetCompositionString(context,ResultString,null,0);if(size<=0||size>65536)return "";var buffer=new byte[size];int read=ImmGetCompositionString(context,ResultString,buffer,buffer.Length);return read>0?Encoding.Unicode.GetString(buffer,0,read&~1):"";}
        finally{ImmReleaseContext(Handle,context);}
    }
    internal static bool IsEditingKey(Keys key){return key==Keys.Back||key==Keys.Delete||key==Keys.Enter||key==Keys.Tab||key==Keys.Escape||key==Keys.Left||key==Keys.Right||key==Keys.Up||key==Keys.Down||key==Keys.Home||key==Keys.End||key==Keys.PageUp||key==Keys.PageDown||key==Keys.Insert;}
    internal static bool NeedsAnchorUpdate(int notification){return notification==3||notification==5;}
    static bool ShouldForward(Keys keyData) {
        Keys key=keyData&Keys.KeyCode;
        bool modifier=key==Keys.ControlKey||key==Keys.LControlKey||key==Keys.RControlKey||key==Keys.ShiftKey||key==Keys.LShiftKey||key==Keys.RShiftKey||key==Keys.Menu||key==Keys.LMenu||key==Keys.RMenu||key==Keys.LWin||key==Keys.RWin;
        return IsEditingKey(key)||((keyData&Keys.Control)!=0&&!modifier);
    }
    internal static bool IsLocalShortcut(Keys keyData,bool windows) {
        Keys key=keyData&Keys.KeyCode;
        return windows||(keyData&Keys.Alt)!=0||key==Keys.LWin||key==Keys.RWin||key==Keys.ProcessKey||
            ((keyData&Keys.Control)!=0&&key==Keys.Space)||((keyData&(Keys.Control|Keys.Shift))==(Keys.Control|Keys.Shift)&&key==Keys.Escape);
    }
    static bool WindowsModifierDown(){return (GetKeyState(0x5B)&0x8000)!=0||(GetKeyState(0x5C)&0x8000)!=0;}
    [StructLayout(LayoutKind.Sequential)] struct NativePoint {public int X,Y;public NativePoint(int x,int y){X=x;Y=y;}}
    [StructLayout(LayoutKind.Sequential)] struct NativeRect {public int Left,Top,Right,Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct CompositionForm {public int Style;public NativePoint Position;public NativeRect Area;}
    [StructLayout(LayoutKind.Sequential)] struct CandidateForm {public int Index,Style;public NativePoint Position;public NativeRect Area;}
    [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr window);
    [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr window,IntPtr context);
    [DllImport("imm32.dll",EntryPoint="ImmGetCompositionStringW")] static extern int ImmGetCompositionString(IntPtr context,int kind,byte[] buffer,int size);
    [DllImport("imm32.dll")] static extern bool ImmSetCompositionWindow(IntPtr context,ref CompositionForm value);
    [DllImport("imm32.dll")] static extern bool ImmSetCandidateWindow(IntPtr context,ref CandidateForm value);
    [DllImport("imm32.dll")] static extern bool ImmNotifyIME(IntPtr context,int action,int index,int value);
    [DllImport("user32.dll")] static extern bool SetCaretPos(int x,int y);
    [DllImport("user32.dll")] static extern bool HideCaret(IntPtr window);
    [DllImport("user32.dll")] static extern bool ShowCaret(IntPtr window);
    [DllImport("user32.dll")] static extern short GetKeyState(int key);
}

// IMM can synchronously send another notification from a position API call.
// This guard is UI-thread local and also releases correctly after an exception.
sealed class ImeAnchorGuard {
    bool updating;
    public void Run(Action update){if(updating)return;updating=true;try{update();}finally{updating=false;}}
}

// Small deterministic state machine, separate from native IME message delivery.
sealed class ImeCommitState {
    public event Action<string> Committed;
    public bool Composing {get;private set;}
    string echo="",high="";
    public void BeginComposition(){Composing=true;echo="";high="";}
    public void CommitComposition(string text){if(string.IsNullOrEmpty(text))return;echo+=text;Emit(text);}
    public void EndComposition(){Composing=false;high="";}
    public void NewPhysicalKey(){echo="";}
    public void NewExplicitText(){echo="";high="";}
    public bool ConsumeNativeEcho(char value){if(echo.Length==0)return false;if(echo[0]!=value){echo="";return false;}echo=echo.Substring(1);return true;}
    public void DirectText(string text){if(!Composing)Emit(text);}
    public void Reset(){Composing=false;echo=high="";}
    void Emit(string text) {
        if(string.IsNullOrEmpty(text))return;
        text=high+text;high="";var valid=new StringBuilder(text.Length);
        for(int i=0;i<text.Length;i++) {
            char c=text[i];if(char.IsHighSurrogate(c)){if(i+1==text.Length){high=c.ToString();break;}if(char.IsLowSurrogate(text[i+1])){valid.Append(c).Append(text[++i]);}continue;}
            if(!char.IsLowSurrogate(c)&&(!char.IsControl(c)||c=='\r'||c=='\n'||c=='\t'))valid.Append(c);
        }
        if(valid.Length>0){var handler=Committed;if(handler!=null)handler(valid.ToString());}
    }
}
