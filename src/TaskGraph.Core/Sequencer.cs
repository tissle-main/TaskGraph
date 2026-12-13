namespace TaskGraph.Core;

/// <summary>
/// A work item placed at its execution step: a User Story (its own work) or a separate task.
/// Items with the same step can run in parallel.
/// </summary>
public sealed record PlannedItem(string Id, string Title, string StoryId, int Step, WorkItem Source)
{
    /// <summary>The item is a User Story itself, not a separate task.</summary>
    public bool IsStory => Source is Story;
}

/// <summary>A row of the diagram: a User Story with its separate tasks, or a technical group.</summary>
public sealed record PlannedStory(
    string Id, string Title, bool IsTechnical, int FirstStep, int LastStep,
    IReadOnlyList<string> ItemIds, Story Source);

/// <summary>
/// An arrow for the diagram: From provides what To requires.
/// Soft: To may start with a test double. Capabilities: what flows along the arrow.
/// </summary>
public sealed record DependencyEdge(string From, string To, bool Soft, IReadOnlyList<string> Capabilities);

public sealed class Plan
{
    public required IReadOnlyList<PlannedStory> Stories { get; init; }

    /// <summary>Every work item: User Stories and separate tasks.</summary>
    public required IReadOnlyList<PlannedItem> Items { get; init; }

    public required IReadOnlyList<DependencyEdge> Edges { get; init; }

    /// <summary>Capability name -> the item that provides it.</summary>
    public required IReadOnlyDictionary<string, string> Providers { get; init; }

    /// <summary>Hard predecessors of every item. The source of truth for chains.</summary>
    public required IReadOnlyDictionary<string, IReadOnlySet<string>> Predecessors { get; init; }

    /// <summary>Number of steps: the length of the longest chain of hard needs.</summary>
    public required int Steps { get; init; }

    public PlannedItem Item(string id) => Items.First(t => t.Id == id);
    public PlannedStory Story(string id) => Stories.First(s => s.Id == id);

    /// <summary>How many items sit at a step, i.e. how much can run in parallel there.</summary>
    public int Width(int step) => Items.Count(t => t.Step == step);

    /// <summary>Items that need a capability, hard or soft.</summary>
    public IReadOnlyList<string> Consumers(string capability) =>
        Items.Where(t => (t.Source.Requires ?? []).Concat(t.Source.SoftRequires ?? []).Contains(capability))
             .Select(t => t.Id).ToList();

    /// <summary>
    /// Items that close an acceptance criterion, given as "US-08/AC-1": the story itself
    /// (it closes its own criteria) and every item that lists the criterion in covers.
    /// </summary>
    public IReadOnlyList<string> CoveringItems(string criterion)
    {
        var story = criterion[..criterion.IndexOf('/')];
        return Items.Where(t => (t.IsStory && t.Id == story) ||
                                (t.Source.Covers ?? []).Any(c => (c.Contains('/') ? c : $"{t.StoryId}/{c}") == criterion))
                    .Select(t => t.Id).ToList();
    }

    /// <summary>Requirements of an item: its story's ones and, for a task, its own.</summary>
    public IReadOnlyList<string> RequirementsOf(string itemId)
    {
        var t = Item(itemId);
        var story = Story(t.StoryId).Source;
        return (story.Requirements ?? []).Concat(t.IsStory ? [] : t.Source.Requirements ?? []).Distinct().ToList();
    }

    /// <summary>All items that must be done before <paramref name="itemId"/> (hard needs, transitively).</summary>
    public IReadOnlySet<string> Upstream(string itemId) => Walk(itemId, n => Predecessors[n]);

    /// <summary>All items that wait for <paramref name="itemId"/> (hard needs, transitively).</summary>
    public IReadOnlySet<string> Downstream(string itemId) =>
        Walk(itemId, n => Predecessors.Where(p => p.Value.Contains(n)).Select(p => p.Key));

    private static HashSet<string> Walk(string start, Func<string, IEnumerable<string>> next)
    {
        var seen = new HashSet<string>();
        var stack = new Stack<string>([start]);
        while (stack.Count > 0)
            foreach (var m in next(stack.Pop()))
                if (seen.Add(m)) stack.Push(m);
        return seen;
    }
}

/// <summary>
/// Places every work item at an execution step (spec: "Кроки виконання"). No durations are involved:
/// an item waits for the providers of what it requires, and its step is one more than theirs.
/// Expects a document that passed <see cref="Validator"/>.
/// </summary>
public static class Sequencer
{
    /// <summary>Work items of a document in file order: each User Story, then its separate tasks.</summary>
    public static IEnumerable<(WorkItem Item, Story Story)> WorkItems(IEnumerable<Story> stories)
    {
        foreach (var s in stories)
        {
            if (!s.IsTechnical) yield return (s, s);
            foreach (var t in s.Tasks ?? []) yield return (t, s);
        }
    }

    public static Plan? Compute(TaskGraphDocument doc, Diagnostics d)
    {
        var stories = doc.Stories ?? [];
        var items = WorkItems(stories).ToList();
        var providers = items
            .SelectMany(x => (x.Item.Provides ?? []).Select(c => (c, Id: x.Item.Id!)))
            .ToDictionary(p => p.c, p => p.Id);

        var preds = items.ToDictionary(x => x.Item.Id!, _ => new HashSet<string>());
        foreach (var (item, _) in items)
            foreach (var c in item.Requires ?? [])
                if (providers[c] != item.Id) preds[item.Id!].Add(providers[c]);

        // Topological order with a readable cycle report.
        var order = new List<string>();
        var state = new Dictionary<string, int>();
        var path = new List<string>();
        bool Visit(string n)
        {
            if (state.GetValueOrDefault(n) == 2) return true;
            if (state.GetValueOrDefault(n) == 1)
            {
                var cycle = path.Skip(path.IndexOf(n)).Append(n);
                d.Error("cycle", "Цикл залежностей: " + string.Join(" → ", cycle), n);
                return false;
            }
            state[n] = 1; path.Add(n);
            foreach (var p in preds[n].Order()) if (!Visit(p)) return false;
            state[n] = 2; path.RemoveAt(path.Count - 1); order.Add(n);
            return true;
        }
        foreach (var (item, _) in items) if (!Visit(item.Id!)) return null;

        var step = new Dictionary<string, int>();
        foreach (var n in order) step[n] = 1 + preds[n].Select(p => step[p]).DefaultIfEmpty(0).Max();

        var planned = items.Select(x => new PlannedItem(x.Item.Id!, x.Item.Title!, x.Story.Id!, step[x.Item.Id!], x.Item)).ToList();

        var plannedStories = stories.Select(s =>
        {
            var ids = planned.Where(p => p.StoryId == s.Id).Select(p => p.Id).ToList();
            var steps = ids.Select(i => step[i]).ToList();
            return new PlannedStory(s.Id!, s.Title!, s.IsTechnical, steps.Min(), steps.Max(), ids, s);
        }).ToList();

        return new Plan
        {
            Stories = plannedStories,
            Items = planned,
            Edges = BuildEdges(items, providers),
            Providers = providers,
            Predecessors = preds.ToDictionary(p => p.Key, p => (IReadOnlySet<string>)p.Value),
            Steps = step.Values.DefaultIfEmpty(0).Max(),
        };
    }

    /// <summary>Arrows for the diagram, one per (provider, consumer) pair with the capabilities that flow along it.</summary>
    private static List<DependencyEdge> BuildEdges(List<(WorkItem Item, Story Story)> items, Dictionary<string, string> providers)
    {
        var map = new Dictionary<(string From, string To), (bool Soft, List<string> Caps)>();
        void Add(string capability, string to, bool soft)
        {
            var from = providers[capability];
            if (from == to) return;
            map[(from, to)] = map.TryGetValue((from, to), out var e) ? (e.Soft && soft, [.. e.Caps, capability]) : (soft, [capability]);
        }

        foreach (var (item, _) in items)
        {
            foreach (var c in item.Requires ?? []) Add(c, item.Id!, false);
            foreach (var c in item.SoftRequires ?? []) Add(c, item.Id!, true);
        }
        return map.Select(kv => new DependencyEdge(kv.Key.From, kv.Key.To, kv.Value.Soft, kv.Value.Caps)).ToList();
    }
}
