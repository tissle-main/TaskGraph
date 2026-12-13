namespace TaskGraph.Core;

/// <summary>
/// Which fields each kind of requirement has, which of them are required and which values are allowed
/// (spec: "Вимоги"). A requirement without a kind has only the common fields.
/// </summary>
public static class RequirementRules
{
    /// <summary>Kind -> Ukrainian name for messages and the site.</summary>
    public static readonly IReadOnlyDictionary<string, string> Kinds = new Dictionary<string, string>
    {
        [Requirement.Business] = "бізнес-вимога",
        [Requirement.User] = "вимога користувача",
        [Requirement.Functional] = "функціональна",
        [Requirement.NonFunctional] = "нефункціональна",
        [Requirement.Constraint] = "обмеження",
        [Requirement.BusinessRule] = "бізнес-правило",
        [Requirement.Interface] = "інтерфейс чи дані",
        [Requirement.Transition] = "перехідна",
    };

    /// <summary>Every field except id, title, kind and related: JSON name -> value.</summary>
    public static IEnumerable<(string Field, string? Value)> TextFields(Requirement r) =>
    [
        ("text", r.Text), ("source", r.Source), ("rationale", r.Rationale), ("priority", r.Priority), ("owner", r.Owner),
        ("goal", r.Goal), ("metric", r.Metric), ("target", r.Target), ("scope_out", r.ScopeOut),
        ("who", r.Who), ("can", r.Can), ("conditions", r.Conditions),
        ("ears", r.Ears), ("verification", r.Verification), ("fit_criterion", r.FitCriterion),
        ("quality", r.Quality), ("measure", r.Measure), ("method", r.Method), ("minimum", r.Minimum), ("applies_to", r.AppliesTo),
        ("category", r.Category), ("consequences", r.Consequences), ("formula", r.Formula),
        ("parties", r.Parties), ("channel", r.Channel), ("format", r.Format), ("frequency", r.Frequency), ("on_error", r.OnError),
        ("done_condition", r.DoneCondition), ("when", r.When), ("after", r.After),
    ];

    private static readonly HashSet<string> Common = ["text", "source", "rationale", "priority", "owner"];

    /// <summary>Kind -> fields of that kind on top of the common ones.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> KindFields = new Dictionary<string, string[]>
    {
        [Requirement.Business] = ["goal", "metric", "target", "scope_out"],
        [Requirement.User] = ["who", "can", "conditions"],
        [Requirement.Functional] = ["ears", "verification", "fit_criterion"],
        [Requirement.NonFunctional] = ["quality", "measure", "method", "target", "minimum", "applies_to"],
        [Requirement.Constraint] = ["category", "consequences"],
        [Requirement.BusinessRule] = ["category", "formula", "applies_to"],
        [Requirement.Interface] = ["parties", "channel", "format", "fields", "frequency", "on_error"],
        [Requirement.Transition] = ["done_condition", "when", "after"],
    };

    private static readonly Dictionary<string, string[]> Required = new()
    {
        [Requirement.Business] = ["goal"],
        [Requirement.User] = ["who", "can"],
        [Requirement.Functional] = ["text"],
        [Requirement.NonFunctional] = ["quality", "target"],
        [Requirement.Constraint] = ["text"],
        [Requirement.BusinessRule] = ["text"],
        [Requirement.Transition] = ["text", "done_condition"],
    };

    /// <summary>Allowed values of fields with a closed set; "category" depends on the kind.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> Values = new Dictionary<string, string[]>
    {
        ["priority"] = ["must", "should", "could", "wont"],
        ["ears"] = ["always", "event", "state", "unwanted", "optional"],
        ["verification"] = ["test", "inspection", "demonstration", "analysis"],
        ["quality"] = ["performance", "reliability", "security", "usability", "availability", "maintainability", "portability", "compatibility"],
        ["channel"] = ["file", "api", "queue", "event", "email"],
        ["category:" + Requirement.Constraint] = ["technology", "law", "standard", "budget", "organization"],
        ["category:" + Requirement.BusinessRule] = ["constraint", "computation", "inference", "permission"],
    };

    /// <summary>
    /// Kinds that must reach a story or a task. A business goal is reached through other requirements
    /// and a constraint holds for the whole system, so they are not expected to be referenced.
    /// </summary>
    public static bool MustBeImplemented(Requirement r) => r.Kind is not (Requirement.Business or Requirement.Constraint);

    public static void Check(Requirement r, string path, Diagnostics d)
    {
        if (r.Kind is { } kind && !KindFields.ContainsKey(kind))
        {
            d.Error("bad-kind", $"Невідомий вид вимоги «{kind}»: дозволено {string.Join(", ", KindFields.Keys)}.", path + ".kind");
            return;
        }

        var allowed = new HashSet<string>(Common);
        if (r.Kind is not null) allowed.UnionWith(KindFields[r.Kind]);
        var what = r.Kind is null ? "вимоги без виду (kind)" : RequirementRules.Kinds[r.Kind];

        foreach (var (field, value) in TextFields(r).Append(("fields", r.Fields is null ? null : "")))
        {
            if (value is null) continue;
            if (!allowed.Contains(field))
            {
                d.Error("requirement-field", $"Поле {field} не належить до полів: {what}.", $"{path}.{field}");
                continue;
            }
            var key = field == "category" ? $"category:{r.Kind}" : field;
            if (Values.TryGetValue(key, out var values) && !values.Contains(value))
                d.Error("bad-value", $"{field}: «{value}» не підходить; дозволено {string.Join(", ", values)}.", $"{path}.{field}");
        }

        if (r.Kind is null) return;
        foreach (var field in Required.GetValueOrDefault(r.Kind, []))
            if (string.IsNullOrWhiteSpace(TextFields(r).First(f => f.Field == field).Value))
                d.Error("required", $"Для виду «{what}» потрібне поле {field}.", $"{path}.{field}");
        if (r.Kind == Requirement.Interface && r.Fields is not { Count: > 0 } && string.IsNullOrWhiteSpace(r.Format))
            d.Error("required", "Для інтерфейсу чи даних потрібне поле fields або format.", path);
    }
}
