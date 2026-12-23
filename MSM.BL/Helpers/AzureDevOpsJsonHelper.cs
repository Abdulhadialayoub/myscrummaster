using System.Globalization;
using System.Text.Json;

namespace MSM.BL.Helpers;

/// <summary>Reads the Azure DevOps JSON shared by webhooks and the REST sync.</summary>
public static class AzureDevOpsJsonHelper
{
    public static string? GetString(JsonElement element, string propertyName)
        => element.TryGetProperty(propertyName, out var prop) && prop.ValueKind == JsonValueKind.String
            ? prop.GetString()
            : null;

    public static string? GetNestedString(JsonElement element, string parentName, string childName)
        => element.TryGetProperty(parentName, out var parent) && parent.ValueKind == JsonValueKind.Object
            ? GetString(parent, childName)
            : null;

    public static string? GetIntAsString(JsonElement element, string propertyName)
    {
        if (!element.TryGetProperty(propertyName, out var prop))
            return null;

        return prop.ValueKind switch
        {
            JsonValueKind.Number => prop.GetRawText(),
            JsonValueKind.String => prop.GetString(),
            _ => null
        };
    }

    public static DateTime? ParseUtc(string? value)
        => DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var dto)
            ? dto.UtcDateTime
            : null;

    public static string? StripRefsHeads(string? refName)
    {
        if (string.IsNullOrWhiteSpace(refName))
            return null;

        const string prefix = "refs/heads/";
        return refName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            ? refName[prefix.Length..]
            : refName;
    }
}
