using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace DanskAdresseMcp.Tools;

/// <summary>
/// The SDK binds arguments before a tool method runs, and reports a failure only as "An error occurred invoking …".
/// This filter turns that into a tool error that names the parameter.
/// </summary>
internal static class ArgumentErrors
{
    public static IMcpServerBuilder WithArgumentErrors(this IMcpServerBuilder builder) =>
        builder.WithRequestFilters(filters => filters.AddCallToolFilter(next => async (request, ct) =>
        {
            try
            {
                return await next(request, ct);
            }
            // The binder's exceptions name no parameter, so look for it in the arguments. If none is wrong, the
            // failure is something else and stays as it is.
            catch (Exception ex) when (ex is ArgumentException or JsonException
                && request.MatchedPrimitive is McpServerTool tool
                && Problems(tool.ProtocolTool.InputSchema, request.Params?.Arguments) is { Length: > 0 } problems)
            {
                var message = $"Invalid arguments for {tool.ProtocolTool.Name}: {string.Join("; ", problems)}.";
                return new CallToolResult { IsError = true, Content = [new TextContentBlock { Text = message }] };
            }
        }));

    private static string[] Problems(JsonElement schema, IDictionary<string, JsonElement>? arguments)
    {
        var required = schema.TryGetProperty("required", out var names)
            ? names.EnumerateArray().Select(n => n.GetString()).ToHashSet()
            : [];

        var problems = new List<string>();
        foreach (var parameter in schema.GetProperty("properties").EnumerateObject())
        {
            if (arguments is null || !arguments.TryGetValue(parameter.Name, out var value))
            {
                if (required.Contains(parameter.Name)) problems.Add($"{parameter.Name} is missing");
            }
            else if (Expected(parameter.Value, value) is { } expected)
            {
                problems.Add($"{parameter.Name} must be {expected}");
            }
        }

        return [.. problems];
    }

    /// <summary>What the parameter takes, or null if the value fits. Like the SDK, numbers may arrive as strings.</summary>
    private static string? Expected(JsonElement parameter, JsonElement value)
    {
        var isString = value.ValueKind == JsonValueKind.String;
        var isNumber = value.ValueKind == JsonValueKind.Number;
        return parameter.TryGetProperty("type", out var type) && type.ValueKind == JsonValueKind.String
            ? type.GetString() switch
            {
                "string" when !isString => "a string",
                "integer" when !(isNumber && value.TryGetInt32(out _) ||
                    isString && int.TryParse(value.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _))
                    => "a whole number",
                "number" when !(isNumber ||
                    isString && double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    => "a number, with a decimal point",
                _ => null,
            }
            : null;
    }
}
