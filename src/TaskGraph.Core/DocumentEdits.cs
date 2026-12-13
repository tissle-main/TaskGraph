namespace TaskGraph.Core;

/// <summary>
/// Edits that keep a document consistent: renaming an id also renames every reference to it,
/// so an editor (a person or an agent) does not leave dangling links behind.
/// </summary>
public static class DocumentEdits
{
    private static IEnumerable<WorkItem> Work(TaskGraphDocument doc) =>
        (doc.Stories ?? []).SelectMany(s => (s.Tasks ?? []).Cast<WorkItem>().Prepend(s));

    private static void Replace(List<string>? list, string from, string to)
    {
        if (list is null) return;
        for (var i = 0; i < list.Count; i++)
            if (list[i] == from) list[i] = to;
    }

    public static void RenameRequirement(TaskGraphDocument doc, string from, string to)
    {
        foreach (var r in doc.Requirements ?? [])
        {
            if (r.Id == from) r.Id = to;
            Replace(r.Related, from, to);
        }
        foreach (var w in Work(doc)) Replace(w.Requirements, from, to);
    }

    public static void RenameCapability(TaskGraphDocument doc, string from, string to)
    {
        foreach (var c in doc.Capabilities ?? []) if (c.Id == from) c.Id = to;
        foreach (var w in Work(doc))
        {
            Replace(w.Provides, from, to);
            Replace(w.Requires, from, to);
            Replace(w.SoftRequires, from, to);
        }
    }

    public static void RenameDecision(TaskGraphDocument doc, string from, string to)
    {
        foreach (var x in doc.Decisions ?? []) if (x.Id == from) x.Id = to;
        foreach (var w in Work(doc)) Replace(w.Decisions, from, to);
    }

    /// <summary>Renames a story or a task. A story's criteria are referred to as "US-08/AC-1", so those follow too.</summary>
    public static void RenameItem(TaskGraphDocument doc, string from, string to)
    {
        foreach (var w in Work(doc)) if (w.Id == from) w.Id = to;
        var prefix = from + "/";
        foreach (var w in Work(doc))
            if (w.Covers is { } covers)
                for (var i = 0; i < covers.Count; i++)
                    if (covers[i].StartsWith(prefix, StringComparison.Ordinal)) covers[i] = to + "/" + covers[i][prefix.Length..];
    }

    /// <summary>Renames a criterion of a story, in "AC-1" covers of its tasks and "US-08/AC-1" covers elsewhere.</summary>
    public static void RenameCriterion(TaskGraphDocument doc, Story story, string from, string to)
    {
        foreach (var a in story.Acceptance ?? []) if (a.Id == from) a.Id = to;
        foreach (var t in story.Tasks ?? []) Replace(t.Covers, from, to);
        foreach (var w in Work(doc)) Replace(w.Covers, $"{story.Id}/{from}", $"{story.Id}/{to}");
    }

    /// <summary>A free id like "REQ-035" built from a prefix and the ids already taken.</summary>
    public static string NextId(IEnumerable<string?> taken, string prefix, int width = 3)
    {
        var set = taken.OfType<string>().ToHashSet();
        for (var n = 1; ; n++)
        {
            var id = prefix + n.ToString(new string('0', width), System.Globalization.CultureInfo.InvariantCulture);
            if (!set.Contains(id)) return id;
        }
    }
}
