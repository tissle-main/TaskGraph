namespace TaskGraph.Core;

public sealed record LoadResult(TaskGraphDocument? Document, Plan? Plan, Diagnostics Diagnostics)
{
    public bool Success => Plan is not null && !Diagnostics.HasErrors;
}

/// <summary>Parse, validate and place tasks at steps in one call.</summary>
public static class TaskGraphLoader
{
    public static LoadResult FromJson(string json)
    {
        var d = new Diagnostics();
        var doc = TaskGraphJson.Parse(json, d);
        return Finish(doc, d);
    }

    public static LoadResult Finish(TaskGraphDocument? doc, Diagnostics d)
    {
        if (doc is null || d.HasErrors) return new(doc, null, d);
        Validator.Validate(doc, d);
        if (d.HasErrors) return new(doc, null, d);
        return new(doc, Sequencer.Compute(doc, d), d);
    }
}
