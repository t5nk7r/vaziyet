using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.NetworkInformation;

namespace Vaziyet.Desktop;

public enum NetworkAccessState
{
    /// <summary>Tabletten gelen bağlantılara izin veriliyor.</summary>
    Ready,
    /// <summary>Ağ "Genel" türünde ve Vaziyet'e bu ağ türü için izin yok.</summary>
    PublicNetwork,
    /// <summary>Güvenlik duvarında Vaziyet'i engelleyen bir kural var.</summary>
    Blocked,
    /// <summary>İzin kuralı yok (ya da başka bir ağ türü için var).</summary>
    NotAllowed,
    /// <summary>Durum okunamadı.</summary>
    Unknown,
}

public sealed record NetworkAccessReport(NetworkAccessState State, string Message, bool OnPublicNetwork);

/// <summary>
/// Windows Güvenlik Duvarı'nın tabletten gelen bağlantıları geçirip geçirmeyeceğini denetler ve
/// yönetici izniyle düzeltir. Okuma yönetici yetkisi istemez (HNetCfg.FwPolicy2 COM nesnesi).
/// En sık sorun: Windows'un izin sorusu ağ "Genel" türündeyken sorulur ve kural yalnızca Genel ağ
/// için oluşur; kullanıcı ağı sonradan "Özel" yapınca bağlantılar engellenir.
/// </summary>
public static class NetworkAccess
{
    private const int Inbound = 1, Allow = 1, Block = 0;
    private const int ProfileDomain = 1, ProfilePrivate = 2, ProfilePublic = 4, ProfileAll = 0x7FFFFFFF;
    private const int ProtocolTcp = 6, ProtocolAny = 256;
    private const string RuleName = "Vaziyet (tablet erişimi)";

    private static string ExePath => Environment.ProcessPath ?? "";

    public static NetworkAccessReport Check(int port)
    {
        try
        {
            dynamic policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", throwOnError: true)!)!;
            int current = policy.CurrentProfileTypes;
            var onPublic = (current & ProfilePublic) != 0;

            var firewallOn = false;
            foreach (var p in new[] { ProfileDomain, ProfilePrivate, ProfilePublic })
                if ((current & p) != 0 && IsFirewallEnabled(policy, p)) firewallOn = true;
            if (!firewallOn)
                return new(NetworkAccessState.Ready, "Güvenlik duvarı kapalı; tabletten bağlanılabilir.", onPublic);

            bool allowed = false, blocked = false;
            foreach (dynamic rule in policy.Rules)
            {
                if (!(bool)rule.Enabled || (int)rule.Direction != Inbound) continue;
                int profiles = rule.Profiles;
                if (profiles != ProfileAll && (profiles & current) == 0) continue;
                int protocol = rule.Protocol;
                if (protocol != ProtocolTcp && protocol != ProtocolAny) continue;
                if (!AppliesTo((string?)rule.ApplicationName, (string?)rule.LocalPorts, port)) continue;

                if ((int)rule.Action == Block) blocked = true;
                else if ((int)rule.Action == Allow) allowed = true;
            }

            if (blocked)
                return new(NetworkAccessState.Blocked, "Windows Güvenlik Duvarı Vaziyet'i engelliyor; tablet bağlanamaz.", onPublic);
            if (allowed)
                return new(NetworkAccessState.Ready, "Hazır: tabletten gelen bağlantılara izin veriliyor.", onPublic);
            if (onPublic)
                return new(NetworkAccessState.PublicNetwork,
                    "Ağınız \"Genel\" olarak ayarlı; Windows bu ağda gelen bağlantıları engelliyor. Ev ağıysa \"Özel\" yapın.", onPublic);
            return new(NetworkAccessState.NotAllowed, "Güvenlik duvarında Vaziyet için izin yok; tablet bağlanamaz.", onPublic);
        }
        catch (Exception ex)
        {
            return new(NetworkAccessState.Unknown, $"Güvenlik duvarı durumu okunamadı ({ex.Message}).", false);
        }
    }

    private static bool IsFirewallEnabled(dynamic policy, int profile)
    {
        try { return (bool)policy.FirewallEnabled[profile]; }
        catch { return true; } // okunamazsa açık say (temkinli taraf)
    }

    /// <summary>Kural bu programa mı ait, yoksa programdan bağımsız olarak bu portu mu kapsıyor?</summary>
    private static bool AppliesTo(string? application, string? localPorts, int port)
    {
        if (!string.IsNullOrEmpty(application))
        {
            try
            {
                var full = Path.GetFullPath(Environment.ExpandEnvironmentVariables(application));
                return string.Equals(full, ExePath, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }
        if (string.IsNullOrEmpty(localPorts) || localPorts == "*") return false; // tüm programlar + tüm portlar: genel kural, sayma
        foreach (var part in localPorts.Split(','))
        {
            var p = part.Trim();
            var dash = p.IndexOf('-');
            if (dash > 0 && int.TryParse(p[..dash], out var lo) && int.TryParse(p[(dash + 1)..], out var hi) && port >= lo && port <= hi) return true;
            if (int.TryParse(p, out var single) && single == port) return true;
        }
        return false;
    }

    /// <summary>
    /// Vaziyet'in eski (ör. yalnızca Genel ağ için oluşmuş ya da engelleyen) kurallarını silip
    /// Özel ve Etki alanı ağları için tek bir izin kuralı ekler. Windows yönetici onayı (UAC) sorar.
    /// </summary>
    /// <returns>Kullanıcı onay verip işlem bittiyse true.</returns>
    public static async Task<bool> FixAsync(int port)
    {
        var exe = ExePath;
        var cmd = $"/c netsh advfirewall firewall delete rule name=all program=\"{exe}\" & " +
                  $"netsh advfirewall firewall add rule name=\"{RuleName}\" dir=in action=allow program=\"{exe}\" " +
                  $"protocol=TCP localport={port} profile=private,domain";
        try
        {
            using var p = Process.Start(new ProcessStartInfo("cmd.exe", cmd)
            {
                UseShellExecute = true,
                Verb = "runas",
                WindowStyle = ProcessWindowStyle.Hidden,
            });
            if (p is null) return false;
            await p.WaitForExitAsync();
            return true;
        }
        catch (Win32Exception) // kullanıcı onay penceresinde "Hayır" dedi
        {
            return false;
        }
    }

    /// <summary>Ağ türünü (Genel/Özel) değiştirmek için Windows ayarlarının ilgili sayfasını açar.</summary>
    public static void OpenNetworkSettings()
    {
        var wifi = NetworkInterface.GetAllNetworkInterfaces().Any(n =>
            n.OperationalStatus == OperationalStatus.Up &&
            n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 &&
            n.GetIPProperties().GatewayAddresses.Count > 0);
        try
        {
            Process.Start(new ProcessStartInfo(wifi ? "ms-settings:network-wifi" : "ms-settings:network-ethernet") { UseShellExecute = true });
        }
        catch { }
    }
}
