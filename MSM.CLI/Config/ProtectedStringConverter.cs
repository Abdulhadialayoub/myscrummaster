using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MSM.CLI.Config;

/// <summary>Encrypts a secret in the settings file with the Windows account of the user (DPAPI).</summary>
internal sealed class ProtectedStringConverter : JsonConverter<string>
{
    private const string Prefix = "dpapi:";

    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var value = reader.GetString();
        // Files from older versions hold the plain value.
        if (value is null || !value.StartsWith(Prefix, StringComparison.Ordinal))
            return value;
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(value[Prefix.Length..]), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            // Copied from another computer or account: the user signs in again.
            return null;
        }
    }

    // shortcut: outside Windows the value stays plain in a file only its owner can read, use a system keychain when msm ships there
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WriteStringValue(OperatingSystem.IsWindows() && value.Length > 0
            ? Prefix + Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser))
            : value);
}
