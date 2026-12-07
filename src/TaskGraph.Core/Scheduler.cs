namespace TaskGraph.Core;

/// <summary>A unit of work: a subtask, or a task without subtasks.</summary>
public sealed record ScheduledUnit(
    string Id, string Title, string TaskId, string LaneId,
    decimal Start, decimal End, decimal Float, WorkItem Source)
{
    public decimal Estimate => End - Start;
    public bool IsCritical => Float == 0;
}

public sealed record ScheduledTask(
    string Id, string Title, string LaneId, decimal Start, decimal End,
    bool IsCritical, IReadOnlyList<string> UnitIds, TaskItem Source);

public sealed record ScheduledMilestone(string Id, string Title, decimal At);

/// <summary>An arrow for the diagram: From must be finished before To (Soft: may start with a test double).</summary>
public sealed record DependencyEdge(string From, string To, bool Soft);

public sealed class Schedule
{
    public required IReadOnlyList<Lane> Lanes { get; init; }
    public required IReadOnlyList<ScheduledUnit> Units { get; init; }
    public required IReadOnlyList<ScheduledTask> Tasks { get; init; }
    public required IReadOnlyList<ScheduledMilestone> Milestones { get; init; }
    public required IReadOnlyList<DependencyEdge> Edges { get; init; }
    public required decimal End { get; init; }
    public required string UnitsLabel { get; init; }

    public ScheduledUnit Unit(string id) => Units.First(u => u.Id == id);
    public ScheduledTask Task(string id) => Tasks.First(t => t.Id == id);

    /// <summary>Smallest float among a lane's units: how far the whole lane can slip.</summary>
    public decimal LaneFloat(string laneId) =>
        Units.Where(u => u.LaneId == laneId).Select(u => u.Float).DefaultIfEmpty(0).Min();

    /// <summary>All units that must finish before <paramref name="unitId"/> (hard arrows only, transitively).</summary>
    public IReadOnlySet<string> Upstream(string unitId) => Walk(unitId, e => e.To, e => e.From);

    /// <summary>All units that wait for <paramref name="unitId"/> (hard arrows only, transitively).</summary>
    public IReadOnlySet<string> Downstream(string unitId) => Walk(unitId, e => e.From, e => e.To);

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
/// Computes positions in relative units from 0 (no dates), float and the critical path.
/// Rules: spec section "Правила розрахунку розкладу". Expects a document that passed <see cref="Validator"/>.
/// </summary>
public static class Scheduler
{
    public static Schedule? Compute(TaskGraphDocument doc, Diagnostics d)
    {
        var tasks = doc.Tasks ?? [];
        var milestones = (doc.Milestones ?? []).ToDictionary(m => m.Id!);
        var taskById = tasks.ToDictionary(t => t.Id!);

        // Units in file order, with their task.
        var units = new List<(WorkItem Item, TaskItem Task)>();
        foreach (var t in tasks)
            if (t.Subtasks is { Count: > 0 }) units.AddRange(t.Subtasks.Select(s => ((WorkItem)s, t)));
            else units.Add((t, t));
        var unitById = units.ToDictionary(u => u.Item.Id!);
        var unitsOfTask = tasks.ToDictionary(t => t.Id!, t => units.Where(u => u.Task == t).Select(u => u.Item.Id!).ToList());

        // A reference expands to units. Milestones expand through their own after.
        List<string> Expand(string id, HashSet<string> visiting)
        {
            if (unitById.ContainsKey(id)) return [id];
            if (taskById.ContainsKey(id)) return unitsOfTask[id];
            if (!visiting.Add(id)) throw new CycleException([.. visiting, id]);
            var result = milestones[id].After!.SelectMany(r => Expand(r, visiting)).Distinct().ToList();
            visiting.Remove(id);
            return result;
        }

        var preds = units.ToDictionary(u => u.Item.Id!, _ => new HashSet<string>());
        try
        {
            foreach (var (item, task) in units)
            {
                var refs = (item.After ?? []).Concat(item == (WorkItem)task ? [] : task.After ?? []);
                foreach (var r in refs) preds[item.Id!].UnionWith(Expand(r, []));
            }
        }
        catch (CycleException ex)
        {
            d.Error("cycle", "Цикл через віхи: " + string.Join(" → ", ex.Path), ex.Path[0]);
            return null;
        }

        // One performer per lane: each unit waits for the previous unit of its lane.
        var lastInLane = new Dictionary<string, string>();
        foreach (var (item, task) in units)
        {
            if (lastInLane.TryGetValue(task.Lane!, out var prev)) preds[item.Id!].Add(prev);
            lastInLane[task.Lane!] = item.Id!;
        }

        // Topological order with cycle report.
        var order = new List<string>();
        var state = new Dictionary<string, int>();
        var path = new List<string>();
        bool Visit(string n)
        {
            if (state.GetValueOrDefault(n) == 2) return true;
            if (state.GetValueOrDefault(n) == 1)
            {
                var cycle = path.Skip(path.IndexOf(n)).Append(n).ToList();
                d.Error("cycle", "Цикл залежностей (з урахуванням порядку в потоках): " + string.Join(" → ", cycle), n);
                return false;
            }
            state[n] = 1; path.Add(n);
            foreach (var p in preds[n].Order()) if (!Visit(p)) return false;
            state[n] = 2; path.RemoveAt(path.Count - 1); order.Add(n);
            return true;
        }
        foreach (var (item, _) in units) if (!Visit(item.Id!)) return null;

        decimal Est(string id) => unitById[id].Item.Estimate ?? 1m;
        var es = new Dictionary<string, decimal>();
        var ef = new Dictionary<string, decimal>();
        foreach (var n in order)
        {
            es[n] = preds[n].Select(p => ef[p]).DefaultIfEmpty(0m).Max();
            ef[n] = es[n] + Est(n);
        }
        var end = ef.Values.DefaultIfEmpty(0m).Max();

        var succ = units.ToDictionary(u => u.Item.Id!, _ => new List<string>());
        foreach (var (n, ps) in preds) foreach (var p in ps) succ[p].Add(n);
        var ls = new Dictionary<string, decimal>();
        foreach (var n in Enumerable.Reverse(order))
        {
            var lf = succ[n].Select(s => ls[s]).DefaultIfEmpty(end).Min();
            ls[n] = lf - Est(n);
        }

        var scheduled = units.Select(u => new ScheduledUnit(
            u.Item.Id!, u.Item.Title!, u.Task.Id!, u.Task.Lane!,
            es[u.Item.Id!], ef[u.Item.Id!], ls[u.Item.Id!] - es[u.Item.Id!], u.Item)).ToList();
        var byId = scheduled.ToDictionary(u => u.Id);

        var schedTasks = tasks.Select(t =>
        {
            var ids = unitsOfTask[t.Id!];
            return new ScheduledTask(t.Id!, t.Title!, t.Lane!,
                ids.Min(i => byId[i].Start), ids.Max(i => byId[i].End),
                ids.Any(i => byId[i].IsCritical), ids, t);
        }).ToList();

        var schedMilestones = (doc.Milestones ?? []).Select(m =>
            new ScheduledMilestone(m.Id!, m.Title!, Expand(m.Id!, []).Select(i => ef[i]).DefaultIfEmpty(0m).Max())).ToList();

        return new Schedule
        {
            Lanes = doc.Lanes!,
            Units = scheduled,
            Tasks = schedTasks,
            Milestones = schedMilestones,
            Edges = BuildEdges(units, unitById, taskById, unitsOfTask, byId),
            End = end,
            UnitsLabel = string.IsNullOrWhiteSpace(doc.Units) ? "дні" : doc.Units!,
        };
    }

    /// <summary>
    /// Arrows for the diagram. Lane order and milestones are not drawn (milestones have their own marks).
    /// A reference to a task is drawn from its last unit to the first unit of the dependent task.
    /// </summary>
    private static List<DependencyEdge> BuildEdges(
        List<(WorkItem Item, TaskItem Task)> units,
        Dictionary<string, (WorkItem Item, TaskItem Task)> unitById,
        Dictionary<string, TaskItem> taskById,
        Dictionary<string, List<string>> unitsOfTask,
        Dictionary<string, ScheduledUnit> byId)
    {
        var edges = new List<DependencyEdge>();
        var seen = new HashSet<(string, string)>();
        string? Source(string r) =>
            unitById.ContainsKey(r) ? r :
            taskById.ContainsKey(r) ? unitsOfTask[r].MaxBy(i => byId[i].End) : null;
        void Add(string? from, string to, bool soft)
        {
            if (from is null || from == to || !seen.Add((from, to))) return;
            edges.Add(new DependencyEdge(from, to, soft));
        }

        foreach (var (item, task) in units)
        {
            foreach (var r in item.After ?? []) Add(Source(r), item.Id!, false);
            foreach (var r in item.SoftAfter ?? []) Add(Source(r), item.Id!, true);
        }
        foreach (var task in taskById.Values.Where(t => t.Subtasks is { Count: > 0 }))
        {
            var first = unitsOfTask[task.Id!].MinBy(i => byId[i].Start)!;
            foreach (var r in task.After ?? []) Add(Source(r), first, false);
            foreach (var r in task.SoftAfter ?? []) Add(Source(r), first, true);
        }
        // A hard arrow wins over a soft one between the same pair.
        var hard = edges.Where(e => !e.Soft).Select(e => (e.From, e.To)).ToHashSet();
        return edges.Where(e => !e.Soft || !hard.Contains((e.From, e.To))).ToList();
    }

    private sealed class CycleException(List<string> path) : Exception
    {
        public List<string> Path { get; } = path;
    }
}
