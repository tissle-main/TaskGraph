namespace TaskGraph.Web;

/// <summary>
/// What the page shows: a tab and, in it, a selected story or task, a requirement, or neither.
/// Node is anything else the graph or the editor can select: "cap:session", "dec:DEC-01", "project".
/// </summary>
public sealed record View(string? Task, string? Requirement, string Tab = View.PlanTab, string? Node = null)
{
    public const string PlanTab = "plan", LinksTab = "links", EditorTab = "editor";

    public static readonly View None = new(null, null);

    public static string TabName(string tab) => tab switch
    {
        LinksTab => "Зв'язки",
        EditorTab => "Редактор",
        _ => "План",
    };

    public string Describe() => Task ?? Requirement ?? Node?[(Node.IndexOf(':') + 1)..] ?? TabName(Tab);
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
