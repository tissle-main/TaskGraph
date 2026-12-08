namespace TaskGraph.Core;

/// <summary>A task placed at its execution step. Tasks with the same step can run in parallel.</summary>
public sealed record PlannedTask(string Id, string Title, string StoryId, int Step, WorkTask Source);

public sealed record PlannedStory(
    string Id, string Title, bool IsTechnical, int FirstStep, int LastStep,
    IReadOnlyList<string> TaskIds, Story Source);

/// <summary>
/// An arrow for the diagram: From provides what To requires.
/// Soft: To may start with a test double. ViaStory: the need is declared on To's story,
/// so the arrow stands for every task of that story. Capabilities: what flows along the arrow.
/// </summary>
public sealed record DependencyEdge(string From, string To, bool Soft, bool ViaStory, IReadOnlyList<string> Capabilities);

public sealed class Plan
{
    public required IReadOnlyList<PlannedStory> Stories { get; init; }
    public required IReadOnlyList<PlannedTask> Tasks { get; init; }
    public required IReadOnlyList<DependencyEdge> Edges { get; init; }

    /// <summary>Capability name -> the task that provides it.</summary>
    public required IReadOnlyDictionary<string, string> Providers { get; init; }

    /// <summary>Hard predecessors of every task. The source of truth for chains.</summary>
    public required IReadOnlyDictionary<string, IReadOnlySet<string>> Predecessors { get; init; }

    /// <summary>Number of steps: the length of the longest chain of hard needs.</summary>
    public required int Steps { get; init; }

    public PlannedTask Task(string id) => Tasks.First(t => t.Id == id);
    public PlannedStory Story(string id) => Stories.First(s => s.Id == id);

    /// <summary>How many tasks sit at a step, i.e. how much can run in parallel there.</summary>
    public int Width(int step) => Tasks.Count(t => t.Step == step);

    /// <summary>Tasks that need a capability, hard or soft, directly or through their story.</summary>
    public IReadOnlyList<string> Consumers(string capability) =>
        Tasks.Where(t => Needs(t).Contains(capability)).Select(t => t.Id).ToList();

    /// <summary>Tasks that cover an acceptance criterion, given as "US-08/AC-1".</summary>
    public IReadOnlyList<string> CoveringTasks(string criterion) =>
        Tasks.Where(t => (t.Source.Covers ?? []).Any(c => (c.Contains('/') ? c : $"{t.StoryId}/{c}") == criterion))
             .Select(t => t.Id).ToList();

    /// <summary>Requirements of a task: its story's ones and its own.</summary>
    public IReadOnlyList<string> RequirementsOf(string taskId)
    {
        var t = Task(taskId);
        return (Story(t.StoryId).Source.Requirements ?? []).Concat(t.Source.Requirements ?? []).Distinct().ToList();
    }

    /// <summary>All tasks that must be done before <paramref name="taskId"/> (hard needs, transitively).</summary>
    public IReadOnlySet<string> Upstream(string taskId) => Walk(taskId, n => Predecessors[n]);

    /// <summary>All tasks that wait for <paramref name="taskId"/> (hard needs, transitively).</summary>
    public IReadOnlySet<string> Downstream(string taskId) =>
        Walk(taskId, n => Predecessors.Where(p => p.Value.Contains(n)).Select(p => p.Key));

    private IEnumerable<string> Needs(PlannedTask t)
    {
        var s = Story(t.StoryId).Source;
        return (t.Source.Requires ?? []).Concat(t.Source.SoftRequires ?? [])
            .Concat(s.Requires ?? []);
    }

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
/// Places every task at an execution step (spec: "Кроки виконання"). No durations are involved:
/// a task waits for the providers of what it requires, and its step is one more than theirs.
/// Expects a document that passed <see cref="Validator"/>.
/// </summary>
public static class Sequencer
{
    public static Plan? Compute(TaskGraphDocument doc, Diagnostics d)
    {
        var stories = doc.Stories ?? [];
        var tasks = stories.SelectMany(s => s.Tasks!.Select(t => (Task: t, Story: s))).ToList();
        var providers = tasks
            .SelectMany(x => (x.Task.Provides ?? []).Select(c => (c, Id: x.Task.Id!)))
            .ToDictionary(p => p.c, p => p.Id);

        var preds = tasks.ToDictionary(x => x.Task.Id!, _ => new HashSet<string>());
        foreach (var (task, story) in tasks)
            foreach (var c in (task.Requires ?? []).Concat(story.Requires ?? []))
                if (providers[c] != task.Id) preds[task.Id!].Add(providers[c]);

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
        foreach (var (task, _) in tasks) if (!Visit(task.Id!)) return null;

        var step = new Dictionary<string, int>();
        foreach (var n in order) step[n] = 1 + preds[n].Select(p => step[p]).DefaultIfEmpty(0).Max();

        var planned = tasks.Select(x => new PlannedTask(x.Task.Id!, x.Task.Title!, x.Story.Id!, step[x.Task.Id!], x.Task)).ToList();
        var byId = planned.ToDictionary(t => t.Id);

        var plannedStories = stories.Select(s =>
        {
            var ids = s.Tasks!.Select(t => t.Id!).ToList();
            return new PlannedStory(s.Id!, s.Title!, s.IsTechnical,
                ids.Min(i => byId[i].Step), ids.Max(i => byId[i].Step), ids, s);
        }).ToList();

        return new Plan
        {
            Stories = plannedStories,
            Tasks = planned,
            Edges = BuildEdges(stories, providers, byId),
            Providers = providers,
            Predecessors = preds.ToDictionary(p => p.Key, p => (IReadOnlySet<string>)p.Value),
            Steps = step.Values.DefaultIfEmpty(0).Max(),
        };
    }

    /// <summary>
    /// Arrows for the diagram, one per (provider, consumer) pair with the capabilities that flow along it.
    /// A story-level need is drawn once, to the story's first task, and marked ViaStory.
    /// </summary>
    private static List<DependencyEdge> BuildEdges(
        List<Story> stories, Dictionary<string, string> providers, Dictionary<string, PlannedTask> byId)
    {
        var map = new Dictionary<(string From, string To), (bool Soft, bool ViaStory, List<string> Caps)>();
        void Add(string capability, string to, bool soft, bool viaStory)
        {
            var from = providers[capability];
            if (from == to) return;
            if (map.TryGetValue((from, to), out var e))
                map[(from, to)] = (e.Soft && soft, e.ViaStory && viaStory, [.. e.Caps, capability]);
            else
                map[(from, to)] = (soft, viaStory, [capability]);
        }

        foreach (var s in stories)
        {
            foreach (var t in s.Tasks!)
            {
                foreach (var c in t.Requires ?? []) Add(c, t.Id!, false, false);
                foreach (var c in t.SoftRequires ?? []) Add(c, t.Id!, true, false);
            }
            var first = s.Tasks!.Select(t => t.Id!).MinBy(i => byId[i].Step)!;
            foreach (var c in s.Requires ?? []) Add(c, first, false, true);
        }
        return map.Select(kv => new DependencyEdge(kv.Key.From, kv.Key.To, kv.Value.Soft, kv.Value.ViaStory, kv.Value.Caps)).ToList();
    }
}
