using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;

// Export is local and on demand. Never query devices or write files here.
static class DiagnosticReport {
    const int InputLimit=128*1024;
    static readonly RegexOptions Options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
    static readonly TimeSpan RegexLimit=TimeSpan.FromSeconds(1);
    static Regex Pattern(string value){return new Regex(value,Options,RegexLimit);}
    static readonly Regex SerialField=Pattern(@"\b(?:device\s+serial|serial(?:no|number)?|(?:wireless|device)?identity|设备标识|设备身份|序列号|ro\.(?:boot\.)?serialno)\s*[:=：]\s*([""']?)([^\s,""';]+)\1");
    static readonly Regex DeviceRow=Pattern(@"(?m)(^.*\((?:usb|tcpip)\)\s+)(\S+)(\s+(?:device|offline|unauthorized)\b)");
    static readonly Regex DeviceError=Pattern(@"\bdevice\s+['""]([^'""\r\n]+)['""]");
    static readonly Regex Selector=Pattern(@"(?<![A-Za-z0-9_-])(?:-s|--serial(?:=|\s))\s*([""']?)([^\s""']+)\1");
    static readonly Regex Version=Pattern(@"((?:\bversion|版本|程序集版本)\s*[:=：]\s*)(\d+\.\d+\.\d+\.\d+)");
    static readonly Regex Ipv4=Pattern(@"(?<![\w.])(?:\d{1,3}\.){3}\d{1,3}(?![\w.])");
    static readonly Regex Ipv6=Pattern(@"(?<![\w:])(?:[0-9a-f]{0,4}:){2,}[0-9a-f:.]*(?:%[\w.-]+)?");
    static readonly Regex Mac=Pattern(@"(?<![\w])(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}(?![\w])");
    static readonly Regex Credentials=Pattern(@"\b(token|password|passwd|secret|api[_-]?key|authorization|credential|access[_-]?key)\b([""']?\s*[:=]\s*)(?:""[^""\r\n]*""|'[^'\r\n]*'|\[[^\]\r\n]*\]|[^\s,;{}\r\n]+)");
    static readonly Regex Authorization=Pattern(@"\bauthorization[""']?\s*[:=]\s*[^\r\n]*");
    static readonly Regex Account=Pattern(@"\b(username|userdomain(?:name)?|computername|hostname|machine[_ -]?name|windows[_ -]?user)\b[""']?\s*[:=]\s*[^\r\n]*");
    static readonly Regex Sid=Pattern(@"\bS-1-5-21-(?:\d+-){2,}\d+\b");
    static readonly Regex WifiName=Pattern(@"\b((?:wifi[_ -]?)?(?:ssid|bssid))[""']?\s*[:=：]\s*[^\r\n]*");
    static readonly Regex QuotedPath=Pattern(@"['""](?:[a-z]:[\\/]|\\\\)[^'""\r\n]*['""]");
    static readonly Regex AbsolutePath=Pattern(@"(?<![\w])(?:[a-z]:[\\/]|\\\\)[^\r\n<>""'|]*");
    static readonly Regex AdbHost=Pattern(@"\badb-[\w.-]+\._adb-tls-(?:connect|pairing)\._tcp\b");

    public static string Build(string details,string currentLog,string previousLog) {
        details=BoundInput(details);currentLog=BoundInput(currentLog);previousLog=BoundInput(previousLog);
        var known=Identifiers(details+"\n"+currentLog+"\n"+previousLog);
        var result=new StringBuilder();
        result.AppendLine("飞地 Enclave · 诊断报告");
        result.AppendLine("本文件由用户主动导出；已隐藏常见设备标识、网络地址、本机路径和凭据。分享前仍可检查内容。");
        Section(result,"当前快照",Limit(RedactCore(details,known),8*1024));
        Section(result,"本次连接过程",Limit(RedactCore(currentLog,known),48*1024));
        Section(result,"上次连接记录",Limit(RedactCore(previousLog,known),24*1024));
        return result.ToString();
    }
    public static string Redact(string text) {
        text=BoundInput(text);
        return RedactCore(text,Identifiers(text));
    }
    static string RedactCore(string text,List<string> known) {
        if(text.Length==0)return "";
        try {
            var versions=new List<string>();
            text=Version.Replace(text,m=>{versions.Add(m.Groups[2].Value);return m.Groups[1].Value+"\uE000V"+(versions.Count-1)+"\uE001";});
            text=SerialField.Replace(text,m=>m.Value.Substring(0,m.Groups[2].Index-m.Index)+"[设备标识]");
            text=DeviceRow.Replace(text,m=>m.Groups[1].Value+"[设备标识]"+m.Groups[3].Value);
            text=DeviceError.Replace(text,"device '[设备标识]'");
            text=Selector.Replace(text,"-s [设备标识]");
            text=AdbHost.Replace(text,"[设备标识]");
            foreach(string identifier in known)
                text=Regex.Replace(text,@"(?<![A-Za-z0-9_.:-])"+Regex.Escape(identifier)+@"(?![A-Za-z0-9_.:-])","[设备标识]",Options,RegexLimit);
            text=Authorization.Replace(text,"Authorization=[凭据已隐藏]");
            text=Credentials.Replace(text,m=>m.Groups[1].Value+m.Groups[2].Value+"[凭据已隐藏]");
            text=Account.Replace(text,m=>m.Groups[1].Value+"=[本机标识]");
            text=Sid.Replace(text,"[本机标识]");
            text=WifiName.Replace(text,m=>m.Groups[1].Value+"=[网络名称已隐藏]");
            text=QuotedPath.Replace(text,"'[本机路径]'");
            text=AbsolutePath.Replace(text,m=>HidePath(m.Value));
            text=Ipv6.Replace(text,m=>{IPAddress ip;return IPAddress.TryParse(m.Value,out ip)&&ip.AddressFamily==AddressFamily.InterNetworkV6?"[网络地址]":m.Value;});
            text=Mac.Replace(text,"[网络标识]");
            text=Ipv4.Replace(text,m=>{IPAddress ip;return IPAddress.TryParse(m.Value,out ip)&&ip.AddressFamily==AddressFamily.InterNetwork?"[网络地址]":m.Value;});
            for(int i=0;i<versions.Count;i++)text=text.Replace("\uE000V"+i+"\uE001",versions[i]);
            return text;
        } catch(RegexMatchTimeoutException){return "[记录过于复杂，已省略以避免导出敏感内容]";}
    }
    static string HidePath(string value) {
        // Preserve a common exception/reason suffix outside an unquoted path.
        var suffix=Regex.Match(value,@"(?:\s+(?:ERROR\b|WARN\b|failed\b|timeout\b|Access\s+is\s+denied\b|拒绝|错误|失败)|:\s+).*$",Options,RegexLimit);
        return "[本机路径]"+(suffix.Success?suffix.Value:"");
    }
    static List<string> Identifiers(string text) {
        var result=new List<string>();
        try {
            foreach(Match m in SerialField.Matches(text))AddIdentifier(result,m.Groups[2].Value);
            foreach(Match m in DeviceRow.Matches(text))AddIdentifier(result,m.Groups[2].Value);
            foreach(Match m in DeviceError.Matches(text))AddIdentifier(result,m.Groups[1].Value);
            foreach(Match m in Selector.Matches(text))AddIdentifier(result,m.Groups[2].Value);
        } catch(RegexMatchTimeoutException){result.Clear();}
        return result;
    }
    static void AddIdentifier(List<string> list,string value) {
        if(value.Length==0 || value.StartsWith("[",StringComparison.Ordinal) || list.Contains(value))return;
        if(list.Count<256)list.Add(value);
    }
    static string BoundInput(string text) {
        if(string.IsNullOrEmpty(text))return "";
        if(text.Length<=InputLimit)return text;
        int newline=text.IndexOf('\n',text.Length-InputLimit);
        return newline<0?"[过长单行记录已省略]":"[较早记录已省略]\n"+text.Substring(newline+1);
    }
    static string Limit(string text,int limit) {
        if(text.Length<=limit)return text;
        int newline=text.IndexOf('\n',text.Length-limit);
        return newline<0?"[过长单行记录已省略]":"[较早记录已省略]\n"+text.Substring(newline+1);
    }
    static void Section(StringBuilder text,string title,string content) {
        text.AppendLine();text.AppendLine("=== "+title+" ===");
        text.AppendLine(string.IsNullOrWhiteSpace(content)?"（暂无记录）":content.TrimEnd());
    }
}
