using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Najm.Modules.Administration.Application;

/// <summary>Turns request arguments into audit details: secrets removed, long text cut, the reason picked out.</summary>
public static class AuditSanitizer
{
    public const string Redacted = "[redacted]";
    public const int MaxText = 500;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static readonly string[] SecretParts = ["token", "secret", "password", "otp", "gatecode", "apikey"];

    /// <param name="arguments">Action arguments by name; cancellation tokens and other non-data values should be left out.</param>
    public static (string? Details, string? Reason) Sanitize(IReadOnlyDictionary<string, object?> arguments)
    {
        if (arguments.Count == 0)
        {
            return (null, null);
        }

        var root = new JsonObject();
        foreach (var (name, value) in arguments)
        {
            JsonNode? node;
            try
            {
                node = JsonSerializer.SerializeToNode(value, Options);
            }
            catch (Exception ex) when (ex is NotSupportedException or JsonException or InvalidOperationException)
            {
                node = JsonValue.Create($"[{value?.GetType().Name}]");
            }

            root[name] = Clean(name, node);
        }

        return (root.ToJsonString(Options), FindReason(root));
    }

    public static bool IsSecret(string name)
    {
        var key = name.Replace("_", "", StringComparison.Ordinal).ToLowerInvariant();
        return SecretParts.Any(key.Contains);
    }

    private static JsonNode? Clean(string name, JsonNode? node)
    {
        if (node is null)
        {
            return null;
        }

        if (IsSecret(name))
        {
            return JsonValue.Create(Redacted);
        }

        switch (node)
        {
            case JsonObject obj:
                foreach (var key in obj.Select(p => p.Key).ToList())
                {
                    var child = obj[key];
                    obj[key] = null;
                    obj[key] = Clean(key, child?.DeepClone());
                }

                return obj;
            case JsonArray array:
                var items = array.Select(i => Clean("", i?.DeepClone())).ToList();
                return new JsonArray([.. items]);
            case JsonValue value when value.TryGetValue<string>(out var text) && text.Length > MaxText:
                return JsonValue.Create(text[..MaxText] + "…");
            default:
                return node;
        }
    }

    /// <summary>A <c>reason</c> (or <c>cancellationReason</c>, …) at the top level or one level into the body.</summary>
    private static string? FindReason(JsonObject root)
    {
        static string? In(JsonObject obj) => obj
            .Where(p => p.Key.EndsWith("reason", StringComparison.OrdinalIgnoreCase) && p.Value is JsonValue)
            .Select(p => p.Value!.GetValue<object>()?.ToString())
            .FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));

        return In(root) ?? root.Select(p => p.Value).OfType<JsonObject>().Select(In).FirstOrDefault(r => r is not null);
    }
}
