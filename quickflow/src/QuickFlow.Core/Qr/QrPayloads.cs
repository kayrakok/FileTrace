using System.Text;

namespace QuickFlow.Core.Qr;

public enum WifiSecurity { Wpa, Wep, None }

public enum QrErrorLevel { L, M, Q, H }

/// <summary>Builds standard QR payload strings (the same formats phone cameras understand).</summary>
public static class QrPayloads
{
    /// <summary>WIFI:T:WPA;S:ssid;P:pass;H:false;; with the required escaping of \ ; , : and ".</summary>
    public static string Wifi(string ssid, string? password, WifiSecurity security, bool hidden = false)
    {
        if (string.IsNullOrEmpty(ssid)) throw new ArgumentException("SSID is required.", nameof(ssid));
        var sb = new StringBuilder("WIFI:");
        sb.Append("T:").Append(security switch { WifiSecurity.Wpa => "WPA", WifiSecurity.Wep => "WEP", _ => "nopass" }).Append(';');
        sb.Append("S:").Append(Escape(ssid)).Append(';');
        if (security != WifiSecurity.None) sb.Append("P:").Append(Escape(password ?? "")).Append(';');
        if (hidden) sb.Append("H:true;");
        sb.Append(';');
        return sb.ToString();
    }

    public static string Email(string address, string? subject = null, string? body = null)
    {
        var sb = new StringBuilder("mailto:").Append(address.Trim());
        var q = new List<string>();
        if (!string.IsNullOrEmpty(subject)) q.Add("subject=" + Uri.EscapeDataString(subject));
        if (!string.IsNullOrEmpty(body)) q.Add("body=" + Uri.EscapeDataString(body));
        if (q.Count > 0) sb.Append('?').Append(string.Join('&', q));
        return sb.ToString();
    }

    public static string Phone(string number) => "tel:" + new string(number.Where(c => char.IsDigit(c) || c == '+').ToArray());

    public static string Sms(string number, string? message = null)
    {
        var n = new string(number.Where(c => char.IsDigit(c) || c == '+').ToArray());
        return string.IsNullOrEmpty(message) ? "SMSTO:" + n : $"SMSTO:{n}:{message}";
    }

    public static string Url(string url)
    {
        var t = url.Trim();
        if (!t.Contains("://", StringComparison.Ordinal) && !t.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) t = "https://" + t;
        return t;
    }

    private static string Escape(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s)
        {
            if (c is '\\' or ';' or ',' or ':' or '"') sb.Append('\\');
            sb.Append(c);
        }
        return sb.ToString();
    }

    public static bool IsValidEmail(string s)
    {
        var t = s.Trim();
        var at = t.IndexOf('@');
        return at > 0 && at == t.LastIndexOf('@') && t.IndexOf('.', at) > at + 1 && !t.EndsWith('.') && !t.Any(char.IsWhiteSpace);
    }
}
