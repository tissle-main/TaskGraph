using System.Text.RegularExpressions;

namespace TaskGraph.Core;

/// <summary>
/// Structural rules of taskgraph/1 and the rules of capabilities (spec: "Перевірка").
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

        // Stories and tasks share one id space.
        var items = new Dictionary<string, string>();
        void Register(string? id, string path)
        {
            if (!CheckId(id, path, d)) return;
            if (!items.TryAdd(id!, path)) d.Error("duplicate-id", $"Ідентифікатор {id} уже використано ({items[id!]}).", path);
        }

        // Capabilities have their own namespace: name -> (provider task id, path).
        var providers = new Dictionary<string, (string Task, string Path)>();
        var needs = new List<(string Capability, string? Owner, string Path)>();

        void CheckList(List<string>? list, string path)
        {
            if (list is null) return;
            if (list.Count != list.Distinct().Count()) d.Error("duplicate-ref", "Назви повторюються.", path);
            foreach (var c in list)
                if (!IdPattern().IsMatch(c))
                    d.Error("bad-id", $"Назва «{c}» може містити лише латиницю, цифри, «.», «_», «-».", path);
        }

        void Collect(List<string>? list, string? owner, string path)
        {
            CheckList(list, path);
            foreach (var c in list ?? [])
                if (IdPattern().IsMatch(c)) needs.Add((c, owner, path));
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
            Collect(story.Requires, null, path + ".requires");
            Collect(story.SoftRequires, null, path + ".soft_requires");
            WarnOverlap(story.Requires, story.SoftRequires, path, d);

            foreach (var (task, j) in (story.Tasks ?? []).Select((t, j) => (t, j)))
            {
                var tp = $"{path}.tasks[{j}]";
                Register(task.Id, tp);
                if (string.IsNullOrWhiteSpace(task.Title)) d.Error("required", "Потрібна назва (title).", tp + ".title");
                if (task.Status is { } s && !Statuses.Contains(s))
                    d.Error("bad-status", $"Невідомий статус «{s}»: дозволено todo, in_progress, done.", tp + ".status");

                CheckList(task.Provides, tp + ".provides");
                foreach (var c in task.Provides ?? [])
                {
                    if (!IdPattern().IsMatch(c)) continue;
                    if (providers.TryGetValue(c, out var other))
                        d.Error("duplicate-provider", $"«{c}» уже дає задача {other.Task}: у кожної можливості один постачальник.", tp + ".provides");
                    else if (task.Id is not null) providers[c] = (task.Id, tp);
                }
                Collect(task.Requires, task.Id, tp + ".requires");
                Collect(task.SoftRequires, task.Id, tp + ".soft_requires");
                WarnOverlap(task.Requires, task.SoftRequires, tp, d);
            }
        }

        var used = new HashSet<string>();
        foreach (var (c, owner, path) in needs)
        {
            used.Add(c);
            if (!providers.TryGetValue(c, out var p)) d.Error("no-provider", $"Жодна задача не дає «{c}».", path);
            else if (p.Task == owner) d.Error("self-ref", $"Задача потребує «{c}», яку дає сама.", path);
        }
        foreach (var (c, p) in providers)
            if (!used.Contains(c)) d.Warning("unused-provide", $"«{c}» ніхто не потребує.", p.Path + ".provides");
    }

    private static bool CheckId(string? id, string path, Diagnostics d)
    {
        if (string.IsNullOrWhiteSpace(id)) { d.Error("required", "Потрібен id.", path + ".id"); return false; }
        if (!IdPattern().IsMatch(id)) { d.Error("bad-id", $"Ідентифікатор «{id}» може містити лише латиницю, цифри, «.», «_», «-».", path + ".id"); return false; }
        return true;
    }

    private static void WarnOverlap(List<string>? hard, List<string>? soft, string path, Diagnostics d)
    {
        var both = (hard ?? []).Intersect(soft ?? []).ToList();
        if (both.Count > 0) d.Warning("hard-and-soft", $"{string.Join(", ", both)} одночасно в requires і soft_requires; діє requires.", path);
    }
}
