using System.Text.RegularExpressions;

namespace TaskGraph.Core;

/// <summary>
/// Structural rules of taskgraph/1: work items (stories and tasks), capabilities, criteria, decisions, requirements (spec: "Перевірка").
/// Cycles are found by <see cref="Sequencer"/>.
/// </summary>
public static partial class Validator
{
    [GeneratedRegex("^[A-Za-z0-9][A-Za-z0-9._-]*$")]
    private static partial Regex IdPattern();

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
            RequirementRules.Check(req, path, d);
        }
        foreach (var (req, i) in (doc.Requirements ?? []).Select((r, i) => (r, i)))
            foreach (var r in req.Related ?? [])
                if (!reqIds.Contains(r) || r == req.Id)
                    d.Error("unknown-requirement", r == req.Id ? "Вимога не може бути пов'язана сама з собою." : $"Пов'язаної вимоги {r} немає в requirements.", $"requirements[{i}].related");
        var usedRequirements = new HashSet<string>();

        var declared = Declare(doc.Capabilities, "capabilities", d, c => c.Id, c => c.Description, "опис можливості");
        var decisions = Declare(doc.Decisions, "decisions", d, x => x.Id, x => x.Question, "питання (question)");

        void CheckRequirements(List<string>? refs, string path)
        {
            usedRequirements.UnionWith(refs ?? []);
            if (reqIds.Count == 0) return;
            foreach (var r in refs ?? [])
                if (!reqIds.Contains(r)) d.Error("unknown-requirement", $"Вимогу {r} не оголошено в requirements.", path);
        }

        // Acceptance criteria are scoped by story: "AC-1" inside US-08 is "US-08/AC-1" from anywhere else.
        var criteria = new Dictionary<string, string>();
        foreach (var (story, i) in (doc.Stories ?? []).Select((s, i) => (s, i)))
        {
            var local = new HashSet<string>();
            foreach (var (ac, j) in (story.Acceptance ?? []).Select((a, j) => (a, j)))
            {
                var path = $"stories[{i}].acceptance[{j}]";
                if (string.IsNullOrWhiteSpace(ac.Text)) d.Error("required", "Потрібен текст критерію (text).", path + ".text");
                if (!CheckId(ac.Id, path, d)) continue;
                if (!local.Add(ac.Id!)) d.Error("duplicate-id", $"Критерій {ac.Id} у цій історії вже є.", path);
                else if (story.Id is not null) criteria[$"{story.Id}/{ac.Id}"] = path;
            }
        }
        var usedDecisions = new HashSet<string>();

        // Stories and tasks share one id space.
        var items = new Dictionary<string, string>();
        void Register(string? id, string path)
        {
            if (!CheckId(id, path, d)) return;
            if (!items.TryAdd(id!, path)) d.Error("duplicate-id", $"Ідентифікатор {id} уже використано ({items[id!]}).", path);
        }

        // Capabilities have their own namespace: name -> (provider item id, path).
        var providers = new Dictionary<string, (string Item, string Path)>();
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

        // What a User Story and a separate task share: capabilities, criteria, requirements, decisions.
        void CheckWork(WorkItem item, Story story, string path)
        {
            var isStory = item is Story;
            CheckRequirements(item.Requirements, path + ".requirements");

            if (item.Covers is { } covers && covers.Count != covers.Distinct().Count()) d.Error("duplicate-ref", "Критерії повторюються.", path + ".covers");
            foreach (var c in item.Covers ?? [])
            {
                var key = c.Contains('/') ? c : $"{story.Id}/{c}";
                if (isStory && key.StartsWith(story.Id + "/", StringComparison.Ordinal))
                    d.Error("own-acceptance", $"Історія {story.Id} і так закриває свої критерії; у covers історії — лише критерії інших історій.", path + ".covers");
                else if (!criteria.ContainsKey(key))
                    d.Error("unknown-acceptance", c.Contains('/')
                        ? $"Критерію {c} немає: перевірте історію і номер."
                        : $"В історії {story.Id} немає критерію {c}. Критерій іншої історії пишеться як US-08/AC-1.", path + ".covers");
            }

            if (item.Decisions is { } ds && ds.Count != ds.Distinct().Count()) d.Error("duplicate-ref", "Рішення повторюються.", path + ".decisions");
            foreach (var x in item.Decisions ?? [])
            {
                usedDecisions.Add(x);
                if (!decisions.Contains(x)) d.Error("unknown-decision", $"Рішення {x} не оголошено в decisions.", path + ".decisions");
            }

            CheckList(item.Provides, path + ".provides");
            foreach (var c in item.Provides ?? [])
            {
                if (!IdPattern().IsMatch(c)) continue;
                if (providers.TryGetValue(c, out var other))
                    d.Error("duplicate-provider", $"«{c}» уже дає {other.Item}: у кожної можливості один постачальник.", path + ".provides");
                else if (item.Id is not null) providers[c] = (item.Id, path);
            }
            Collect(item.Requires, item.Id, path + ".requires");
            Collect(item.SoftRequires, item.Id, path + ".soft_requires");
            WarnOverlap(item.Requires, item.SoftRequires, path, d);
        }

        if (doc.Stories is not { Count: > 0 }) d.Error("required", "Потрібна щонайменше одна історія.", "stories");
        foreach (var (story, i) in (doc.Stories ?? []).Select((s, i) => (s, i)))
        {
            var path = $"stories[{i}]";
            Register(story.Id, path);
            if (string.IsNullOrWhiteSpace(story.Title)) d.Error("required", "Потрібна назва (title).", path + ".title");
            if (story.Kind is { } k && !Kinds.Contains(k))
                d.Error("bad-kind", $"Невідомий вид «{k}»: дозволено story, technical.", path + ".kind");
            foreach (var (st, j) in (story.Steps ?? []).Select((x, j) => (x, j)))
                if (string.IsNullOrWhiteSpace(st)) d.Error("required", "Порожній крок.", $"{path}.steps[{j}]");

            if (story.IsTechnical)
            {
                // A technical group only holds tasks: the work, its needs and its checks live in them.
                if (story.Tasks is not { Count: > 0 }) d.Error("required", "Технічна група має містити щонайменше одну задачу.", path + ".tasks");
                foreach (var (field, set) in new (string, bool)[]
                {
                    ("as", story.As is not null), ("want", story.Want is not null), ("so_that", story.SoThat is not null),
                    ("acceptance", story.Acceptance is not null), ("steps", story.Steps is not null),
                    ("provides", story.Provides is not null), ("requires", story.Requires is not null),
                    ("soft_requires", story.SoftRequires is not null), ("covers", story.Covers is not null),
                    ("decisions", story.Decisions is not null),
                })
                    if (set) d.Error("group-field", $"Технічна група лише тримає задачі: поле {field} належить задачі.", $"{path}.{field}");
                CheckRequirements(story.Requirements, path + ".requirements");
            }
            else CheckWork(story, story, path);

            foreach (var (task, j) in (story.Tasks ?? []).Select((t, j) => (t, j)))
            {
                var tp = $"{path}.tasks[{j}]";
                Register(task.Id, tp);
                if (string.IsNullOrWhiteSpace(task.Title)) d.Error("required", "Потрібна назва (title).", tp + ".title");
                if (string.IsNullOrWhiteSpace(task.DoneWhen))
                    d.Warning("no-done-when", $"У задачі {task.Id} немає done_when: критеріїв приймання вона не має, тож готовність треба описати.", tp);
                CheckWork(task, story, tp);
            }
        }

        var used = new HashSet<string>();
        foreach (var (c, owner, path) in needs)
        {
            used.Add(c);
            if (!providers.TryGetValue(c, out var p)) d.Error("no-provider", $"Ніхто не дає «{c}».", path);
            else if (p.Item == owner) d.Error("self-ref", $"{owner} потребує «{c}», яку дає сам(а).", path);
        }
        foreach (var (c, p) in providers)
            if (!used.Contains(c)) d.Warning("unused-provide", $"«{c}» ніхто не потребує.", p.Path + ".provides");

        if (doc.Capabilities is not null)
        {
            foreach (var (c, path) in providers.Select(p => (p.Key, p.Value.Path + ".provides")).Concat(needs.Select(n => (n.Capability, n.Path))))
                if (!declared.Contains(c)) d.Error("unknown-capability", $"«{c}» немає в переліку capabilities.", path);
            foreach (var (cap, i) in doc.Capabilities.Select((c, i) => (c, i)))
                if (cap.Id is { } id && !providers.ContainsKey(id) && !used.Contains(id))
                    d.Warning("unused-capability", $"«{id}» ніхто не дає й не потребує.", $"capabilities[{i}]");
        }

        foreach (var (req, i) in (doc.Requirements ?? []).Select((r, i) => (r, i)))
            if (req.Id is { } id && RequirementRules.MustBeImplemented(req) && !usedRequirements.Contains(id))
                d.Warning("unimplemented-requirement", $"Вимогу {id} не реалізує жодна історія чи задача.", $"requirements[{i}]");

        foreach (var (x, i) in (doc.Decisions ?? []).Select((x, i) => (x, i)))
            if (x.Id is { } id && !usedDecisions.Contains(id))
                d.Warning("unused-decision", $"На рішення {id} не посилається жодна історія чи задача.", $"decisions[{i}]");
    }

    /// <summary>Checks a top-level list with ids and a required text field; returns the declared ids.</summary>
    private static HashSet<string> Declare<T>(List<T>? list, string name, Diagnostics d, Func<T, string?> id, Func<T, string?> text, string what)
    {
        var ids = new HashSet<string>();
        foreach (var (item, i) in (list ?? []).Select((x, i) => (x, i)))
        {
            var path = $"{name}[{i}]";
            if (string.IsNullOrWhiteSpace(text(item))) d.Error("required", $"Потрібне {what}.", path);
            if (CheckId(id(item), path, d) && !ids.Add(id(item)!)) d.Error("duplicate-id", $"{id(item)} оголошено двічі.", path);
        }
        return ids;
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
