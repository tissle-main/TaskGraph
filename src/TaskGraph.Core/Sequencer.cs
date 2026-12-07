namespace TaskGraph.Core;

/// <summary>A task placed at its execution step. Tasks with the same step can run in parallel.</summary>
public sealed record PlannedTask(string Id, string Title, string StoryId, int Step, int LatestStep, WorkTask Source)
{
    /// <summary>How many steps the task can move right without moving the end of the plan.</summary>
    public int Slack => LatestStep - Step;
    public bool IsCritical => Slack == 0;
}

public sealed record PlannedStory(
    string Id, string Title, bool IsTechnical, int FirstStep, int LastStep,
    bool IsCritical, IReadOnlyList<string> TaskIds, Story Source);

/// <summary>A milestone is reached when step <see cref="AfterStep"/> is done.</summary>
public sealed record PlannedMilestone(string Id, string Title, int AfterStep);

/// <summary>An arrow for the diagram: From must be done before To (Soft: To may start with a test double).</summary>
public sealed record DependencyEdge(string From, string To, bool Soft);

public sealed class Plan
{
    public required IReadOnlyList<PlannedStory> Stories { get; init; }
    public required IReadOnlyList<PlannedTask> Tasks { get; init; }
    public required IReadOnlyList<PlannedMilestone> Milestones { get; init; }
    public required IReadOnlyList<DependencyEdge> Edges { get; init; }

    /// <summary>Number of steps: the length of the longest chain of hard dependencies.</summary>
    public required int Steps { get; init; }

    public PlannedTask Task(string id) => Tasks.First(t => t.Id == id);
    public PlannedStory Story(string id) => Stories.First(s => s.Id == id);

    /// <summary>How many tasks sit at a step, i.e. how much can run in parallel there.</summary>
    public int Width(int step) => Tasks.Count(t => t.Step == step);

    /// <summary>All tasks that must be done before <paramref name="taskId"/> (hard arrows, transitively).</summary>
    public IReadOnlySet<string> Upstream(string taskId) => Walk(taskId, e => e.To, e => e.From);

    /// <summary>All tasks that wait for <paramref name="taskId"/> (hard arrows, transitively).</summary>
    public IReadOnlySet<string> Downstream(string taskId) => Walk(taskId, e => e.From, e => e.To);

    private HashSet<string> Walk(string start, Func<DependencyEdge, string> from, Func<DependencyEdge, string> to)
    {
        var seen = new HashSet<string>();
        var stack = new Stack<string>([start]);
        while (stack.Count > 0)
        {
            var n = stack.Pop();
            foreach (var e in Edges)
                if (!e.Soft && from(e) == n && seen.Add(to(e))) stack.Push(to(e));
        }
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
        var milestones = (doc.Milestones ?? []).ToDictionary(m => m.Id!);
        var tasks = stories.SelectMany(s => s.Tasks!.Select(t => (Task: t, Story: s))).ToList();
        var taskById = tasks.ToDictionary(x => x.Task.Id!);

        // A reference expands to tasks: a story to all its tasks, a milestone through its own after.
        List<string> Expand(string id, List<string> visiting)
        {
            if (taskById.ContainsKey(id)) return [id];
            if (storyById.TryGetValue(id, out var s)) return s.Tasks!.Select(t => t.Id!).ToList();
            if (visiting.Contains(id)) throw new CycleException([.. visiting, id]);
            visiting.Add(id);
            var result = milestones[id].After!.SelectMany(r => Expand(r, visiting)).Distinct().ToList();
            visiting.RemoveAt(visiting.Count - 1);
            return result;
        }

        var preds = tasks.ToDictionary(x => x.Task.Id!, _ => new HashSet<string>());
        try
        {
            foreach (var (task, story) in tasks)
                foreach (var r in (task.After ?? []).Concat(story.After ?? []))
                    preds[task.Id!].UnionWith(Expand(r, []));
        }
        catch (CycleException ex)
        {
            d.Error("cycle", "Цикл через віхи: " + string.Join(" → ", ex.Path), ex.Path[0]);
            return null;
        }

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
        var steps = step.Values.DefaultIfEmpty(0).Max();

        var succ = tasks.ToDictionary(x => x.Task.Id!, _ => new List<string>());
        foreach (var (n, ps) in preds) foreach (var p in ps) succ[p].Add(n);
        var latest = new Dictionary<string, int>();
        foreach (var n in Enumerable.Reverse(order))
            latest[n] = succ[n].Select(s => latest[s] - 1).DefaultIfEmpty(steps).Min();

        var planned = tasks.Select(x => new PlannedTask(x.Task.Id!, x.Task.Title!, x.Story.Id!,
            step[x.Task.Id!], latest[x.Task.Id!], x.Task)).ToList();
        var byId = planned.ToDictionary(t => t.Id);

        var plannedStories = stories.Select(s =>
        {
            var ids = s.Tasks!.Select(t => t.Id!).ToList();
            return new PlannedStory(s.Id!, s.Title!, s.IsTechnical,
                ids.Min(i => byId[i].Step), ids.Max(i => byId[i].Step),
                ids.Any(i => byId[i].IsCritical), ids, s);
        }).ToList();

        var plannedMilestones = (doc.Milestones ?? []).Select(m => new PlannedMilestone(m.Id!, m.Title!,
            Expand(m.Id!, []).Select(i => step[i]).DefaultIfEmpty(0).Max())).ToList();

        return new Plan
        {
            Stories = plannedStories,
            Tasks = planned,
            Milestones = plannedMilestones,
            Edges = BuildEdges(stories, storyById, taskById.ToDictionary(k => k.Key, v => v.Value.Task), byId),
            Steps = steps,
        };
    }

    /// <summary>
    /// Arrows for the diagram. Milestones are not drawn (they have their own marks).
    /// A reference to a story is drawn from its last task; a story's own after goes to its first task.
    /// </summary>
    private static List<DependencyEdge> BuildEdges(
        List<Story> stories, Dictionary<string, Story> storyById,
        Dictionary<string, WorkTask> taskById, Dictionary<string, PlannedTask> byId)
    {
        var edges = new List<DependencyEdge>();
        var seen = new HashSet<(string, string)>();
        string? Source(string r) =>
            taskById.ContainsKey(r) ? r :
            storyById.TryGetValue(r, out var s) ? s.Tasks!.Select(t => t.Id!).MaxBy(i => byId[i].Step) : null;
        void Add(string? from, string to, bool soft)
        {
            if (from is null || from == to || !seen.Add((from, to))) return;
            edges.Add(new DependencyEdge(from, to, soft));
        }

        foreach (var s in stories)
        {
            foreach (var t in s.Tasks!)
            {
                foreach (var r in t.After ?? []) Add(Source(r), t.Id!, false);
                foreach (var r in t.SoftAfter ?? []) Add(Source(r), t.Id!, true);
            }
            var first = s.Tasks!.Select(t => t.Id!).MinBy(i => byId[i].Step)!;
            foreach (var r in s.After ?? []) Add(Source(r), first, false);
            foreach (var r in s.SoftAfter ?? []) Add(Source(r), first, true);
        }
        var hard = edges.Where(e => !e.Soft).Select(e => (e.From, e.To)).ToHashSet();
        return edges.Where(e => !e.Soft || !hard.Contains((e.From, e.To))).ToList();
    }

    private sealed class CycleException(List<string> path) : Exception
    {
        public List<string> Path { get; } = path;
    }
}
