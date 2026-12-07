using System.Text.RegularExpressions;

namespace TaskGraph.Core;

/// <summary>
/// Structural and reference rules of taskgraph/1 (spec: "Правила перевірки файлу").
/// Cycles are found by <see cref="Scheduler"/>, because they need the lane order too.
/// </summary>
public static partial class Validator
{
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex IdPattern();

    private static readonly HashSet<string> Statuses = ["todo", "in_progress", "done"];

    public static void Validate(TaskGraphDocument doc, Diagnostics d)
    {
        if (doc.Format != TaskGraphDocument.CurrentFormat)
            d.Error("format", $"Очікується format: {TaskGraphDocument.CurrentFormat}, отримано: {doc.Format ?? "нічого"}.", "format");
        if (string.IsNullOrWhiteSpace(doc.Project?.Name))
            d.Error("required", "Потрібна назва проєкту.", "project.name");

        var laneIds = new HashSet<string>();
        if (doc.Lanes is not { Count: > 0 }) d.Error("required", "Потрібен щонайменше один потік.", "lanes");
        foreach (var (lane, i) in (doc.Lanes ?? []).Select((l, i) => (l, i)))
        {
            var path = $"lanes[{i}]";
            if (CheckId(lane.Id, path, d) && !laneIds.Add(lane.Id!)) d.Error("duplicate-id", $"Потік {lane.Id} оголошено двічі.", path);
            if (string.IsNullOrWhiteSpace(lane.Name)) d.Error("required", "Потрібна назва потоку.", path + ".name");
        }

        var reqIds = new HashSet<string>();
        foreach (var (req, i) in (doc.Requirements ?? []).Select((r, i) => (r, i)))
        {
            var path = $"requirements[{i}]";
            if (CheckId(req.Id, path, d) && !reqIds.Add(req.Id!)) d.Error("duplicate-id", $"Вимогу {req.Id} оголошено двічі.", path);
            if (string.IsNullOrWhiteSpace(req.Title)) d.Error("required", "Потрібна назва вимоги.", path + ".title");
        }

        // Tasks, subtasks and milestones share one id space.
        var items = new Dictionary<string, string>(); // id -> path
        var parentOf = new Dictionary<string, string>();
        void Register(string? id, string path)
        {
            if (!CheckId(id, path, d)) return;
            if (!items.TryAdd(id!, path)) d.Error("duplicate-id", $"Ідентифікатор {id} уже використано ({items[id!]}).", path);
        }

        if (doc.Tasks is not { Count: > 0 }) d.Error("required", "Потрібна щонайменше одна задача.", "tasks");
        foreach (var (task, i) in (doc.Tasks ?? []).Select((t, i) => (t, i)))
        {
            var path = $"tasks[{i}]";
            Register(task.Id, path);
            CheckCommon(task, path, d);
            if (string.IsNullOrWhiteSpace(task.Lane)) d.Error("required", "Потрібен потік (lane).", path + ".lane");
            else if (!laneIds.Contains(task.Lane)) d.Error("unknown-lane", $"Потік {task.Lane} не оголошено в lanes.", path + ".lane");

            if (task.Subtasks is not null)
            {
                if (task.Subtasks.Count == 0) d.Error("required", "Список subtasks не може бути порожнім.", path + ".subtasks");
                if (task.Estimate is not null) d.Error("estimate-with-subtasks", "Задача з підзадачами не має власної оцінки: її оцінка — сума підзадач.", path + ".estimate");
                if (task.DoneWhen is not null) d.Warning("done-when-with-subtasks", "Умова готовності задачі з підзадачами — готовність усіх підзадач; done_when задачі ігнорується.", path + ".done_when");
                foreach (var (sub, j) in task.Subtasks.Select((s, j) => (s, j)))
                {
                    var sp = $"{path}.subtasks[{j}]";
                    Register(sub.Id, sp);
                    CheckCommon(sub, sp, d);
                    if (sub.Id is not null && task.Id is not null) parentOf[sub.Id] = task.Id;
                }
            }

            if (reqIds.Count > 0)
                foreach (var r in task.Requirements ?? [])
                    if (!reqIds.Contains(r)) d.Error("unknown-requirement", $"Вимогу {r} не оголошено в requirements.", path + ".requirements");
        }

        foreach (var (m, i) in (doc.Milestones ?? []).Select((m, i) => (m, i)))
        {
            var path = $"milestones[{i}]";
            Register(m.Id, path);
            if (string.IsNullOrWhiteSpace(m.Title)) d.Error("required", "Потрібна назва віхи.", path + ".title");
            if (m.After is not { Count: > 0 }) d.Error("required", "Віха має залежати хоча б від однієї задачі.", path + ".after");
        }

        // References.
        void CheckRefs(string? ownerId, List<string>? refs, string path)
        {
            if (refs is null) return;
            if (refs.Count != refs.Distinct().Count()) d.Error("duplicate-ref", "Посилання повторюються.", path);
            foreach (var r in refs)
            {
                if (!items.ContainsKey(r)) d.Error("unknown-ref", $"Невідомий ідентифікатор {r}.", path);
                else if (r == ownerId) d.Error("self-ref", "Елемент посилається сам на себе.", path);
                else if (ownerId is not null && (parentOf.GetValueOrDefault(ownerId) == r || parentOf.GetValueOrDefault(r) == ownerId))
                    d.Error("parent-ref", $"Задача і її підзадача {r} не можуть залежати одна від одної.", path);
            }
        }

        foreach (var (task, i) in (doc.Tasks ?? []).Select((t, i) => (t, i)))
        {
            var path = $"tasks[{i}]";
            CheckRefs(task.Id, task.After, path + ".after");
            CheckRefs(task.Id, task.SoftAfter, path + ".soft_after");
            WarnOverlap(task, path, d);
            foreach (var (sub, j) in (task.Subtasks ?? []).Select((s, j) => (s, j)))
            {
                var sp = $"{path}.subtasks[{j}]";
                CheckRefs(sub.Id, sub.After, sp + ".after");
                CheckRefs(sub.Id, sub.SoftAfter, sp + ".soft_after");
                WarnOverlap(sub, sp, d);
            }
        }
        foreach (var (m, i) in (doc.Milestones ?? []).Select((m, i) => (m, i)))
            CheckRefs(m.Id, m.After, $"milestones[{i}].after");
    }

    private static bool CheckId(string? id, string path, Diagnostics d)
    {
        if (string.IsNullOrWhiteSpace(id)) { d.Error("required", "Потрібен id.", path + ".id"); return false; }
        if (!IdPattern().IsMatch(id)) { d.Error("bad-id", $"Ідентифікатор «{id}» може містити лише латиницю, цифри, «.», «_», «-».", path + ".id"); return false; }
        return true;
    }

    private static void CheckCommon(WorkItem item, string path, Diagnostics d)
    {
        if (string.IsNullOrWhiteSpace(item.Title)) d.Error("required", "Потрібна назва (title).", path + ".title");
        if (item.Estimate is { } e && (e <= 0 || e % 0.5m != 0))
            d.Error("bad-estimate", $"Оцінка {e} має бути більшою за 0 і кратною 0,5.", path + ".estimate");
        if (item.Status is { } s && !Statuses.Contains(s))
            d.Error("bad-status", $"Невідомий статус «{s}»: дозволено todo, in_progress, done.", path + ".status");
    }

    private static void WarnOverlap(WorkItem item, string path, Diagnostics d)
    {
        var both = (item.After ?? []).Intersect(item.SoftAfter ?? []).ToList();
        if (both.Count > 0) d.Warning("hard-and-soft", $"{string.Join(", ", both)} одночасно в after і soft_after; діє after.", path);
    }
}
