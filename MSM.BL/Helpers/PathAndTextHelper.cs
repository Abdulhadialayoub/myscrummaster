using System.Net;
using System.Net.Sockets;
using System.Text;

namespace MSM.BL.Helpers;

public static class PathAndTextHelper
{
    private static readonly Dictionary<string, string[]> SynonymGroups = new(StringComparer.OrdinalIgnoreCase)
    {
        ["auth"] = ["auth", "authentication", "login", "jwt", "token", "signin", "signup", "register", "authorize", "session", "oauth"],
        ["payment"] = ["payment", "checkout", "billing", "invoice", "stripe", "card", "charge"],
        ["order"] = ["order", "cancel", "cancellation", "fulfillment", "refund"],
        ["user"] = ["user", "account", "profile", "member"],
        ["cart"] = ["cart", "basket"],
        ["notification"] = ["notification", "email", "mail", "sms", "push", "alert"],
        ["report"] = ["report", "analytics", "dashboard", "metrics"],
        ["product"] = ["product", "catalog", "inventory", "stock"]
    };

    private static readonly Dictionary<string, string> WordToCanonicalGroup = BuildReverseLookup();

    private static readonly string[] CommonSuffixes =
    [
        "controller", "service", "repository", "manager", "handler",
        "validator", "mapper", "helper", "middleware", "entity", "dto", "model", "tests", "test"
    ];

    private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "the", "and", "for", "with", "from", "into", "that", "this", "new", "add", "create", "update",
        "cs", "ts", "tsx", "js", "jsx", "json", "src"
    };

    public static string Truncate(string value, int maxLength)
        => value.Length <= maxLength ? value : value[..maxLength];

    public static string NormalizePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        var normalized = path.Trim().Replace('\\', '/');
        while (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];

        return normalized.TrimStart('/');
    }

    public static bool IsSafeHttpUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
               && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
               && string.IsNullOrEmpty(uri.UserInfo);
    }

    public static bool IsSafeExternalHttpsUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(uri.UserInfo)
            || string.IsNullOrWhiteSpace(uri.Host))
        {
            return false;
        }

        var host = uri.DnsSafeHost;
        if (host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (IPAddress.TryParse(host, out var ip) && IsDisallowedIpAddress(ip))
            return false;

        return true;
    }

    public static bool IsDisallowedIpAddress(IPAddress ip)
    {
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();

        if (IPAddress.IsLoopback(ip) || ip.Equals(IPAddress.Any) || ip.Equals(IPAddress.IPv6Any))
            return true;

        if (ip.AddressFamily == AddressFamily.InterNetwork)
        {
            var bytes = ip.GetAddressBytes();
            return bytes[0] == 0
                   || bytes[0] == 10
                   || bytes[0] == 127
                   || (bytes[0] == 100 && bytes[1] is >= 64 and <= 127)
                   || (bytes[0] == 169 && bytes[1] == 254)
                   || (bytes[0] == 172 && bytes[1] is >= 16 and <= 31)
                   || (bytes[0] == 192 && bytes[1] == 168)
                   || bytes[0] >= 224;
        }

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv6Multicast)
                return true;

            var bytes = ip.GetAddressBytes();
            // fc00::/7 Unique Local Addresses
            return (bytes[0] & 0xFE) == 0xFC;
        }

        return true;
    }

    public static string GetFolderPath(string normalizedPath)
    {
        var lastSlash = normalizedPath.LastIndexOf('/');
        return lastSlash > 0 ? normalizedPath[..lastSlash] : string.Empty;
    }

    public static string GetStem(string normalizedPath)
    {
        var fileName = normalizedPath;
        var lastSlash = normalizedPath.LastIndexOf('/');
        if (lastSlash >= 0)
            fileName = normalizedPath[(lastSlash + 1)..];

        var dotIndex = fileName.LastIndexOf('.');
        if (dotIndex > 0)
            fileName = fileName[..dotIndex];

        var lower = fileName.ToLowerInvariant();
        foreach (var suffix in CommonSuffixes)
        {
            if (lower.Length > suffix.Length + 2 && lower.EndsWith(suffix, StringComparison.Ordinal))
            {
                lower = lower[..^suffix.Length];
                break;
            }
        }

        return lower;
    }

    public static HashSet<string> TokenizeWithSynonyms(string? text)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(text))
            return result;

        var current = new StringBuilder();

        foreach (var ch in text)
        {
            if (char.IsLetterOrDigit(ch))
            {
                if (current.Length > 0 && char.IsUpper(ch) && char.IsLower(current[^1]))
                {
                    AddTokenAndSynonyms(current.ToString(), result);
                    current.Clear();
                }

                current.Append(char.ToLowerInvariant(ch));
            }
            else if (current.Length > 0)
            {
                AddTokenAndSynonyms(current.ToString(), result);
                current.Clear();
            }
        }

        if (current.Length > 0)
            AddTokenAndSynonyms(current.ToString(), result);

        return result;
    }

    private static void AddTokenAndSynonyms(string rawToken, HashSet<string> target)
    {
        if (rawToken.Length < 2 || StopWords.Contains(rawToken))
            return;

        target.Add(rawToken);

        if (WordToCanonicalGroup.TryGetValue(rawToken, out var canonical))
        {
            target.Add($"group:{canonical}");
            return;
        }

        // Prefix check for inflected or plural forms (e.g. "payments", "orders", "notifications")
        foreach (var kvp in WordToCanonicalGroup)
        {
            if (kvp.Key.Length >= 4 && rawToken.StartsWith(kvp.Key, StringComparison.Ordinal))
            {
                target.Add($"group:{kvp.Value}");
                break;
            }
        }
    }

    private static Dictionary<string, string> BuildReverseLookup()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (group, words) in SynonymGroups)
        {
            foreach (var word in words)
                map[word] = group;
        }
        return map;
    }
}
