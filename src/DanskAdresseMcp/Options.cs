namespace DanskAdresseMcp;

/// <summary>DanskAdresseAPI settings. Environment variable: DkOpenData__DanskAdresseApi__ApiKey.</summary>
public sealed class DanskAdresseApiOptions
{
    public const string Section = "DkOpenData:DanskAdresseApi";
    private const string Variable = "DkOpenData__DanskAdresseApi__ApiKey";
    private const string BearerScheme = "Bearer";

    /// <summary>The key as configured; send <see cref="Key"/> instead.</summary>
    public string? ApiKey { get; set; }

    /// <summary>The key as it is sent in the Authorization header, or null if there is no usable one.</summary>
    public string? Key { get; private set; }

    /// <summary>One line for each correction of <see cref="ApiKey"/> or reason it is unusable. Never contains the key.</summary>
    public IReadOnlyList<string> KeyWarnings { get; private set; } = [];

    /// <summary>Sets <see cref="Key"/> and <see cref="KeyWarnings"/>; run once, when the options are created.</summary>
    internal void NormalizeKey()
    {
        var raw = ApiKey ?? "";
        var key = raw.Trim();
        var removedSpaces = key.Length != raw.Length;

        // A header value copied together with its scheme, possibly more than once.
        var removedPrefix = false;
        while (StartsWithBearer(key))
        {
            key = key[BearerScheme.Length..].TrimStart();
            removedPrefix = true;
        }

        var compact = string.Concat(key.Where(c => !char.IsWhiteSpace(c)));
        removedSpaces |= compact.Length != key.Length;
        // An HTTP header can't carry non-ASCII, such as curly quotes or an invisible zero-width space.
        var unusable = !compact.All(char.IsAscii);
        Key = unusable || compact.Length == 0 ? null : compact;

        var warnings = new List<string>();
        if (removedSpaces) warnings.Add($"Removed spaces or line breaks from {Variable}.");
        if (removedPrefix) warnings.Add($"Removed the 'Bearer' prefix from {Variable}; set the key alone.");
        if (unusable)
            warnings.Add($"{Variable} contains non-ASCII characters (possibly invisible ones), so no key is sent. Copy the key again.");
        else if (Key is null)
            warnings.Add($"No API key set; DanskAdresseAPI will reject requests. Set {Variable}.");
        KeyWarnings = warnings;
    }

    private static bool StartsWithBearer(string key) =>
        key.StartsWith(BearerScheme, StringComparison.OrdinalIgnoreCase) &&
        (key.Length == BearerScheme.Length || char.IsWhiteSpace(key[BearerScheme.Length]));
}

/// <summary>Server settings. Environment variable: DanskAdresseMcp__ToolTimeoutSeconds.</summary>
public sealed class ServerOptions
{
    public const string Section = "DanskAdresseMcp";
    public const int MinToolTimeoutSeconds = 1;
    public const int MaxToolTimeoutSeconds = 600;

    /// <summary>Time limit for one tool call, however many requests it needs. Keep it below the MCP client's limit.</summary>
    public int ToolTimeoutSeconds { get; set; } = 50;

    public TimeSpan ToolTimeout => TimeSpan.FromSeconds(ToolTimeoutSeconds);
}
