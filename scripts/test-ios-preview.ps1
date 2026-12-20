param(
    [Parameter(Mandatory=$true)][string]$CandidateDirectory,
    [switch]$TestWirelessReceiver,
    [switch]$UpstreamBridge
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class IosSurfaceCheck {
    public delegate bool Callback(IntPtr h,IntPtr value);
    [StructLayout(LayoutKind.Sequential)] public struct Rect {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent,Callback callback,IntPtr value);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h,out Rect rect);
    [DllImport("user32.dll")] public static extern bool IsWindowEnabled(IntPtr h);
    public static IntPtr Find(IntPtr parent,uint process){IntPtr result=IntPtr.Zero;EnumChildWindows(parent,(h,v)=>{uint pid;GetWindowThreadProcessId(h,out pid);if(pid==process){result=h;return false;}return true;},IntPtr.Zero);return result;}
}
'@
$candidate=(Resolve-Path -LiteralPath $CandidateDirectory).Path
$engine=Join-Path $candidate 'components\ios\Enclave.iOS.Engine.exe'
$airPlay=Join-Path $candidate 'components\ios\Wireless\Enclave.iOS.AirPlay.exe'

# The pinned receiver's runtime check exits before it starts listening.
# A real listener is opt-in because the firewall identifies it by its full path.
$check=[Diagnostics.ProcessStartInfo]::new($airPlay,'--check-runtime')
$check.WorkingDirectory=Split-Path $airPlay -Parent
$check.UseShellExecute=$false
$check.CreateNoWindow=$true
$probe=[Diagnostics.Process]::Start($check)
try {
    if(!$probe.WaitForExit(5000)){
        $probe.Kill()
        throw 'AirPlay runtime check timed out'
    }
    if($probe.ExitCode -ne 0){throw "AirPlay runtime check failed with $($probe.ExitCode)"}
    'PASS: AirPlay host loaded its runtime without opening the receiver.'
} finally { $probe.Dispose() }

$modes=@('usb')
if(!$UpstreamBridge){$modes+='direct'}
if($TestWirelessReceiver){$modes+='wireless'}
$profile=Join-Path ([IO.Path]::GetTempPath()) ('EnclaveIosEngineTest-'+[Guid]::NewGuid().ToString('N'))
$surface=[Windows.Forms.Panel]::new()
$surface.Size=[Drawing.Size]::new(440,980)
$handle=$surface.Handle
try {
foreach($mode in $modes) {
    $transport=if($mode -eq 'direct'){'wireless'}else{$mode}
    $start=[Diagnostics.ProcessStartInfo]::new($engine,"--enclave-host $transport light $handle")
    $start.WorkingDirectory=Split-Path $engine -Parent
    $start.UseShellExecute=$false;$start.CreateNoWindow=$true
    $start.RedirectStandardInput=$true;$start.RedirectStandardOutput=$true
    $start.EnvironmentVariables['ENCLAVE_IOS_PROFILE']=$profile
    $start.EnvironmentVariables['ENCLAVE_WIRELESS_DISPLAY']=if($mode -eq 'direct'){'1'}else{'0'}
    $process=[Diagnostics.Process]::Start($start)
    $receiver=@()
    try {
        $ready=$false;$usable=$false;$watch=[Diagnostics.Stopwatch]::StartNew()
        while(!$ready -or !$usable) {
            $remaining=25000-[int]$watch.ElapsedMilliseconds
            if($remaining -le 0){throw "Engine $mode readiness timed out"}
            $line=$process.StandardOutput.ReadLineAsync()
            if(!$line.Wait($remaining) -or $null -eq $line.Result){throw "Engine $mode exited before readiness"}
            if($line.Result -eq "READY $transport"){$ready=$true}
            if($mode -eq 'direct' -and $line.Result -eq 'DIRECT_OFFER setup'){$usable=$true}
            if($mode -eq 'usb' -and $line.Result.StartsWith('DEVICES ')){$usable=$true}
            if($mode -eq 'wireless' -and $line.Result -eq 'RECEIVER 1'){$usable=$true}
            if($line.Result.StartsWith('ERROR ')){throw 'Engine reported an error'}
        }
        $process.Refresh()
        if($process.MainWindowHandle -ne [IntPtr]::Zero){throw 'Engine opened a second application window'}
        if($mode -eq 'usb'){
            $expectedCore=Join-Path $candidate 'components\ios\iPhoneMirror.Core.dll'
            $loaded=@($process.Modules | Where-Object ModuleName -eq 'iPhoneMirror.Core.dll')
            if($loaded.Count -ne 1 -or $loaded[0].FileName -ne $expectedCore){
                throw 'USB engine did not load the core packaged beside it'
            }
            "PASS: USB engine loaded the candidate core, SHA-256 $((Get-FileHash -LiteralPath $expectedCore).Hash)."
        }
        $child=[IosSurfaceCheck]::Find($handle,$process.Id)
        if($child -eq [IntPtr]::Zero -or [IosSurfaceCheck]::IsWindowEnabled($child)){throw 'Missing embedded render surface or it intercepts host input'}
        foreach($size in @(@(280,610),@(620,1100),@(820,440),@(440,980))) {
            $process.StandardInput.WriteLine("SIZE $($size[0]) $($size[1])")
            $resizeWatch=[Diagnostics.Stopwatch]::StartNew()
            do {
                $rect=[IosSurfaceCheck+Rect]::new()
                [void][IosSurfaceCheck]::GetClientRect($child,[ref]$rect)
                if($rect.Right -eq $size[0] -and $rect.Bottom -eq $size[1]){break}
                if($resizeWatch.ElapsedMilliseconds -gt 3000){throw 'Embedded surface resize timed out'}
                Start-Sleep -Milliseconds 20
            } while($true)
        }
        $receiver=@(Get-CimInstance Win32_Process -Filter "ParentProcessId=$($process.Id) AND Name='Enclave.iOS.AirPlay.exe'")
        if($mode -ne 'wireless' -and $receiver.Count -ne 0){throw 'Unexpected wireless receiver'}
        if($mode -eq 'wireless' -and $receiver.Count -ne 1){throw 'Expected exactly one wireless receiver'}
        "PASS: $mode real engine ready, embedded noninteractive render child resizes, no application window."
    } finally {
        $process.StandardInput.Close()
        if(!$process.WaitForExit(15000)){throw "Engine $mode cleanup timed out"}
        if($process.ExitCode -ne 0){throw "Engine $mode failed with $($process.ExitCode)"}
        $process.Dispose()
    }
    foreach($child in $receiver){if(Get-CimInstance Win32_Process -Filter "ProcessId=$($child.ProcessId) AND ParentProcessId=$($child.ParentProcessId)"){throw 'Receiver leaked'}}
    "PASS: $mode EOF shutdown released engine and receiver."
}
} finally {
    $surface.Dispose()
    if(Test-Path -LiteralPath $profile){
        $resolved=(Resolve-Path -LiteralPath $profile).Path
        if($resolved -ne $profile -or (Split-Path $resolved -Parent).TrimEnd('\') -ne ([IO.Path]::GetTempPath()).TrimEnd('\')){throw 'Unexpected temporary profile path'}
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
