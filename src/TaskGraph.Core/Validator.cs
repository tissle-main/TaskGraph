using System.Text.RegularExpressions;

namespace TaskGraph.Core;

/// <summary>
/// Structural and reference rules of taskgraph/1 (spec: "Перевірка").
/// Cycles are found by <see cref="Sequencer"/>.
/// </summary>
public static partial class Validator
{
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex IdPattern();

    private static readonly HashSet<string> Statuses = ["todo", "in_progress", "done"];
    private static readonly HashSet<string> Kinds = [Story.KindStory, Story.KindTechnical];

    public static void Validate(TaskGraphDocument doc, Diagnostics d)
    {
        if (doc.Format != TaskGraphDocument.CurrentFormat)
            d.Error("format", $"Очікується format: {TaskGraphDocument.CurrentFormat}, отримано: {doc.Format ?? "нічого"}.", "format");
        if (string.IsNullOrWhiteSpace(doc.Project?.Name))
            d.Error("required", "Потрібна назва проєкту.", "project.name");

        var reqIds = new HashSet<string>();
        foreach (var (req, i) in (doc.Requirements ?? []).Select((r, i) => (r, i)))
        {
            var path = $"requirements[{i}]";
            if (CheckId(req.Id, path, d) && !reqIds.Add(req.Id!)) d.Error("duplicate-id", $"Вимогу {req.Id} оголошено двічі.", path);
            if (string.IsNullOrWhiteSpace(req.Title)) d.Error("required", "Потрібна назва вимоги.", path + ".title");
        }

        // Stories, tasks and milestones share one id space.
        var items = new Dictionary<string, string>();
        var storyOf = new Dictionary<string, string>();
        void Register(string? id, string path)
        {
            if (!CheckId(id, path, d)) return;
            if (!items.TryAdd(id!, path)) d.Error("duplicate-id", $"Ідентифікатор {id} уже використано ({items[id!]}).", path);
        }

        if (doc.Stories is not { Count: > 0 }) d.Error("required", "Потрібна щонайменше одна історія.", "stories");
        foreach (var (story, i) in (doc.Stories ?? []).Select((s, i) => (s, i)))
        {
            var path = $"stories[{i}]";
            Register(story.Id, path);
            if (string.IsNullOrWhiteSpace(story.Title)) d.Error("required", "Потрібна назва (title).", path + ".title");
            if (story.Kind is { } k && !Kinds.Contains(k))
                d.Error("bad-kind", $"Невідомий вид «{k}»: дозволено story, technical.", path + ".kind");
            if (story.Tasks is not { Count: > 0 }) d.Error("required", "Історія має містити щонайменше одну задачу.", path + ".tasks");
            if (reqIds.Count > 0)
                foreach (var r in story.Requirements ?? [])
                    if (!reqIds.Contains(r)) d.Error("unknown-requirement", $"Вимогу {r} не оголошено в requirements.", path + ".requirements");

            foreach (var (task, j) in (story.Tasks ?? []).Select((t, j) => (t, j)))
            {
                var tp = $"{path}.tasks[{j}]";
                Register(task.Id, tp);
                if (string.IsNullOrWhiteSpace(task.Title)) d.Error("required", "Потрібна назва (title).", tp + ".title");
                if (task.Status is { } s && !Statuses.Contains(s))
                    d.Error("bad-status", $"Невідомий статус «{s}»: дозволено todo, in_progress, done.", tp + ".status");
                if (task.Id is not null && story.Id is not null) storyOf[task.Id] = story.Id;
            }
        }

        foreach (var (m, i) in (doc.Milestones ?? []).Select((m, i) => (m, i)))
        {
            var path = $"milestones[{i}]";
            Register(m.Id, path);
            if (string.IsNullOrWhiteSpace(m.Title)) d.Error("required", "Потрібна назва віхи.", path + ".title");
            if (m.After is not { Count: > 0 }) d.Error("required", "Віха має залежати хоча б від однієї задачі чи історії.", path + ".after");
        }

        void CheckRefs(string? ownerId, List<string>? refs, string path)
        {
            if (refs is null) return;
            if (refs.Count != refs.Distinct().Count()) d.Error("duplicate-ref", "Посилання повторюються.", path);
            foreach (var r in refs)
            {
                if (!items.ContainsKey(r)) d.Error("unknown-ref", $"Невідомий ідентифікатор {r}.", path);
                else if (r == ownerId) d.Error("self-ref", "Елемент посилається сам на себе.", path);
                else if (ownerId is not null && (storyOf.GetValueOrDefault(ownerId) == r || storyOf.GetValueOrDefault(r) == ownerId))
                    d.Error("parent-ref", $"Історія і її задача {r} не можуть залежати одна від одної.", path);
            }
        }

        foreach (var (story, i) in (doc.Stories ?? []).Select((s, i) => (s, i)))
        {
            var path = $"stories[{i}]";
            CheckRefs(story.Id, story.After, path + ".after");
            CheckRefs(story.Id, story.SoftAfter, path + ".soft_after");
            WarnOverlap(story.After, story.SoftAfter, path, d);
            foreach (var (task, j) in (story.Tasks ?? []).Select((t, j) => (t, j)))
            {
                var tp = $"{path}.tasks[{j}]";
                CheckRefs(task.Id, task.After, tp + ".after");
                CheckRefs(task.Id, task.SoftAfter, tp + ".soft_after");
                WarnOverlap(task.After, task.SoftAfter, tp, d);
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

    private static void WarnOverlap(List<string>? after, List<string>? soft, string path, Diagnostics d)
    {
        var both = (after ?? []).Intersect(soft ?? []).ToList();
        if (both.Count > 0) d.Warning("hard-and-soft", $"{string.Join(", ", both)} одночасно в after і soft_after; діє after.", path);
    }
}
