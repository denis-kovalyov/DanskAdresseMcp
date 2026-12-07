using System.Text.Encodings.Web;
using System.Text.Json;

namespace DanskAdresseMcp.Common;

internal static class Json
{
    /// <summary>Options for everything we send to the model; æ/ø/å stay readable instead of æ escapes.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };
}
