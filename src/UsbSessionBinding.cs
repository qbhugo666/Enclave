using System;
using System.Text.RegularExpressions;

// Read the selected physical device from this scrcpy process, never from a fresh
// `adb -d` lookup that could silently select another phone after unplugging.
sealed class UsbSessionBinding {
    static readonly Regex Selected=new Regex(@"\AINFO:\s+-->\s+\(usb\)\s+(\S+)\s+device(?:\s+.*)?\z",RegexOptions.CultureInvariant);
    static readonly Regex SelectedInfo=new Regex(@"\AINFO:\s+-->",RegexOptions.CultureInvariant);
    readonly object sync=new object();
    DeviceTarget selectedTarget;
    string serial;
    bool ambiguous;

    public void Observe(string line) {
        if(line==null || !SelectedInfo.IsMatch(line))return;
        lock(sync) {
            if(ambiguous)return;
            var selected=Selected.Match(line);
            string value=selected.Success?selected.Groups[1].Value:null;
            if(!DeviceTarget.ValidId(value) || value.IndexOf(':')>=0 || value.StartsWith("emulator-",StringComparison.Ordinal) || value.IndexOf("adb-tls-connect",StringComparison.Ordinal)>=0 || serial!=null && serial!=value) {
                ambiguous=true;selectedTarget=null;return;
            }
            if(selectedTarget==null){serial=value;selectedTarget=DeviceTarget.Serial(value,false);}
        }
    }
    public bool TryGetTarget(out DeviceTarget target) {
        lock(sync) {
            target=selectedTarget;
            return target!=null;
        }
    }
}
