namespace TaskGraph.Web;

/// <summary>What the page shows: a selected task, a highlighted requirement, or neither.</summary>
public sealed record View(string? Task, string? Requirement)
{
    public static readonly View None = new(null, null);

    public bool IsNone => Task is null && Requirement is null;

    public string Describe() => Task ?? Requirement ?? "загальний вигляд";
}

/// <summary>
/// The user's path through tasks and requirements, mirrored from browser history:
/// the URL holds the current view, this list remembers the neighbours to label Back and Forward.
/// </summary>
public sealed class Trail
{
    private readonly List<View> views = [View.None];
    private int index;

    public View? Previous => index > 0 ? views[index - 1] : null;
    public View? Next => index < views.Count - 1 ? views[index + 1] : null;

    public void Reset(View current)
    {
        views.Clear();
        views.Add(current);
        index = 0;
    }

    /// <summary>A new step forward: whatever was ahead is dropped, as in a browser.</summary>
    public void Push(View view)
    {
        views.RemoveRange(index + 1, views.Count - index - 1);
        views.Add(view);
        index++;
    }

    /// <summary>The browser moved through history on its own (Back, Forward, mouse buttons).</summary>
    public void Moved(View view)
    {
        if (Previous == view) index--;
        else if (Next == view) index++;
        else Reset(view);
    }
}
