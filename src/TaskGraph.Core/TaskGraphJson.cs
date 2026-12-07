using System.Text.Json;
using System.Text.Json.Serialization;

namespace TaskGraph.Core;

/// <summary>Reads taskgraph/1 from JSON. Unknown fields (for example a date) are rejected.</summary>
public static class TaskGraphJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static TaskGraphDocument? Parse(string json, Diagnostics diagnostics)
    {
        try
        {
            var doc = JsonSerializer.Deserialize<TaskGraphDocument>(json, Options);
            if (doc is null) diagnostics.Error("empty", "Файл порожній.");
            return doc;
        }
        catch (JsonException ex)
        {
            diagnostics.Error("syntax", ex.Message, ex.Path);
            return null;
        }
    }
}
