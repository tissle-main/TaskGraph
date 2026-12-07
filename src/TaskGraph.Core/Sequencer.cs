namespace TaskGraph.Core;

/// <summary>A task placed at its execution step. Tasks with the same step can run in parallel.</summary>
public sealed record PlannedTask(string Id, string Title, string StoryId, int Step, WorkTask Source);

public sealed record PlannedStory(
    string Id, string Title, bool IsTechnical, int FirstStep, int LastStep,
    IReadOnlyList<string> TaskIds, Story Source);

/// <summary>
/// An arrow for the diagram: From must be done before To (Soft: To may start with a test double).
/// ViaStory: the dependency names a whole story or sits on a story, so one arrow stands for many.
/// </summary>
public sealed record DependencyEdge(string From, string To, bool Soft, bool ViaStory = false);

public sealed class Plan
{
    public required IReadOnlyList<PlannedStory> Stories { get; init; }
    public required IReadOnlyList<PlannedTask> Tasks { get; init; }
    public required IReadOnlyList<DependencyEdge> Edges { get; init; }

    /// <summary>Hard predecessors of every task, story references expanded. The source of truth for chains.</summary>
    public required IReadOnlyDictionary<string, IReadOnlySet<string>> Predecessors { get; init; }

    /// <summary>Number of steps: the length of the longest chain of hard dependencies.</summary>
    public required int Steps { get; init; }

    public PlannedTask Task(string id) => Tasks.First(t => t.Id == id);
    public PlannedStory Story(string id) => Stories.First(s => s.Id == id);

    /// <summary>How many tasks sit at a step, i.e. how much can run in parallel there.</summary>
    public int Width(int step) => Tasks.Count(t => t.Step == step);

    /// <summary>All tasks that must be done before <paramref name="taskId"/> (hard dependencies, transitively).</summary>
    public IReadOnlySet<string> Upstream(string taskId) => Walk(taskId, n => Predecessors[n]);

    /// <summary>All tasks that wait for <paramref name="taskId"/> (hard dependencies, transitively).</summary>
    public IReadOnlySet<string> Downstream(string taskId) =>
        Walk(taskId, n => Predecessors.Where(p => p.Value.Contains(n)).Select(p => p.Key));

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
/// a task's step is one more than the latest step among the tasks it must wait for.
/// Expects a document that passed <see cref="Validator"/>.
/// </summary>
public static class Sequencer
{
    public static Plan? Compute(TaskGraphDocument doc, Diagnostics d)
    {
        var stories = doc.Stories ?? [];
        var storyById = stories.ToDictionary(s => s.Id!);
        var tasks = stories.SelectMany(s => s.Tasks!.Select(t => (Task: t, Story: s))).ToList();
        var taskById = tasks.ToDictionary(x => x.Task.Id!, x => x.Task);

        // A reference to a story means all of its tasks.
        IEnumerable<string> Expand(string id) =>
            taskById.ContainsKey(id) ? [id] : storyById[id].Tasks!.Select(t => t.Id!);

        var preds = tasks.ToDictionary(x => x.Task.Id!, _ => new HashSet<string>());
        foreach (var (task, story) in tasks)
            foreach (var r in (task.After ?? []).Concat(story.After ?? []))
                preds[task.Id!].UnionWith(Expand(r));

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
            Edges = BuildEdges(stories, storyById, taskById, byId),
            Predecessors = preds.ToDictionary(p => p.Key, p => (IReadOnlySet<string>)p.Value),
            Steps = step.Values.DefaultIfEmpty(0).Max(),
        };
    }

    /// <summary>
    /// Arrows for the diagram. A reference to a story is drawn from its last task;
    /// a story's own after goes to its first task.
    /// </summary>
    private static List<DependencyEdge> BuildEdges(
        List<Story> stories, Dictionary<string, Story> storyById,
        Dictionary<string, WorkTask> taskById, Dictionary<string, PlannedTask> byId)
    {
        var edges = new List<DependencyEdge>();
        var seen = new HashSet<(string, string)>();
        string Source(string r) =>
            taskById.ContainsKey(r) ? r : storyById[r].Tasks!.Select(t => t.Id!).MaxBy(i => byId[i].Step)!;
        void Add(string from, string to, bool soft, bool viaStory)
        {
            if (from == to || !seen.Add((from, to))) return;
            edges.Add(new DependencyEdge(from, to, soft, viaStory));
        }

        foreach (var s in stories)
        {
            foreach (var t in s.Tasks!)
            {
                foreach (var r in t.After ?? []) Add(Source(r), t.Id!, false, storyById.ContainsKey(r));
                foreach (var r in t.SoftAfter ?? []) Add(Source(r), t.Id!, true, storyById.ContainsKey(r));
            }
            var first = s.Tasks!.Select(t => t.Id!).MinBy(i => byId[i].Step)!;
            foreach (var r in s.After ?? []) Add(Source(r), first, false, true);
            foreach (var r in s.SoftAfter ?? []) Add(Source(r), first, true, true);
        }
        var hard = edges.Where(e => !e.Soft).Select(e => (e.From, e.To)).ToHashSet();
        return edges.Where(e => !e.Soft || !hard.Contains((e.From, e.To))).ToList();
    }
}
