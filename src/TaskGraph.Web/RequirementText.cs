using TaskGraph.Core;

namespace TaskGraph.Web;

/// <summary>Ukrainian labels for requirement fields and their closed values, in the order the panel shows them.</summary>
public static class RequirementText
{
    public static readonly (string Field, string Label)[] Fields =
    [
        ("goal", "Ціль"), ("metric", "Показник успіху"), ("scope_out", "Не входить"),
        ("who", "Хто"), ("can", "Може"), ("conditions", "Умови"),
        ("ears", "Шаблон EARS"), ("verification", "Перевірка"), ("fit_criterion", "Критерій перевірки"),
        ("quality", "Атрибут якості"), ("measure", "Що вимірюємо"), ("method", "Як вимірюємо"),
        ("target", "Цільове значення"), ("minimum", "Мінімально прийнятно"), ("applies_to", "Де діє"),
        ("category", "Категорія"), ("formula", "Формула"), ("consequences", "Наслідки"),
        ("parties", "Сторони"), ("channel", "Спосіб"), ("format", "Формат"), ("frequency", "Частота"), ("on_error", "При збої"),
        ("done_condition", "Завершено, коли"), ("when", "Коли"), ("after", "Після переходу"),
        ("rationale", "Обґрунтування"), ("owner", "Власник"), ("source", "Джерело"),
    ];

    private static readonly Dictionary<string, string> Values = new()
    {
        ["always"] = "завжди", ["event"] = "на подію", ["state"] = "у стані", ["unwanted"] = "небажана ситуація", ["optional"] = "для функції",
        ["test"] = "тест", ["inspection"] = "перегляд", ["demonstration"] = "демонстрація", ["analysis"] = "аналіз",
        ["performance"] = "продуктивність", ["reliability"] = "надійність", ["security"] = "безпека", ["usability"] = "зручність",
        ["availability"] = "доступність", ["maintainability"] = "супроводжуваність", ["portability"] = "переносимість", ["compatibility"] = "сумісність",
        ["technology"] = "технологія", ["law"] = "закон", ["standard"] = "стандарт", ["budget"] = "бюджет", ["organization"] = "організація",
        ["constraint"] = "обмеження", ["computation"] = "розрахунок", ["inference"] = "висновок", ["permission"] = "дозвіл",
        ["file"] = "файл", ["api"] = "API", ["queue"] = "черга", ["email"] = "email",
        ["must"] = "Must", ["should"] = "Should", ["could"] = "Could", ["wont"] = "Won't",
    };

    /// <summary>Filled fields of a requirement with their labels; closed values are translated.</summary>
    public static IEnumerable<(string Label, string Value)> Filled(Requirement r)
    {
        var values = RequirementRules.TextFields(r).ToDictionary(f => f.Field, f => f.Value);
        foreach (var (field, label) in Fields)
            if (values.GetValueOrDefault(field) is { Length: > 0 } v)
                yield return (label, Values.GetValueOrDefault(v, v));
    }

    public static string Label(string field) => field switch
    {
        "text" => "Текст",
        "priority" => "Пріоритет",
        "fields" => "Поля даних",
        _ => Fields.FirstOrDefault(f => f.Field == field).Label ?? field,
    };

    /// <summary>The value as people read it: "на подію" for "event"; anything else unchanged.</summary>
    public static string ValueName(string value) => Values.GetValueOrDefault(value, value);

    /// <summary>Choices of a field with a closed set of values, or null for free text.</summary>
    public static IEnumerable<(string Value, string Text)>? Choices(string field, string? kind) =>
        RequirementRules.Values.TryGetValue(field == "category" ? $"category:{kind}" : field, out var values)
            ? values.Select(v => (v, ValueName(v)))
            : null;

    public static string? Get(Requirement r, string field) => RequirementRules.TextFields(r).FirstOrDefault(f => f.Field == field).Value;

    public static void Set(Requirement r, string field, string? v)
    {
        switch (field)
        {
            case "text": r.Text = v; break;
            case "source": r.Source = v; break;
            case "rationale": r.Rationale = v; break;
            case "priority": r.Priority = v; break;
            case "owner": r.Owner = v; break;
            case "goal": r.Goal = v; break;
            case "metric": r.Metric = v; break;
            case "target": r.Target = v; break;
            case "scope_out": r.ScopeOut = v; break;
            case "who": r.Who = v; break;
            case "can": r.Can = v; break;
            case "conditions": r.Conditions = v; break;
            case "ears": r.Ears = v; break;
            case "verification": r.Verification = v; break;
            case "fit_criterion": r.FitCriterion = v; break;
            case "quality": r.Quality = v; break;
            case "measure": r.Measure = v; break;
            case "method": r.Method = v; break;
            case "minimum": r.Minimum = v; break;
            case "applies_to": r.AppliesTo = v; break;
            case "category": r.Category = v; break;
            case "consequences": r.Consequences = v; break;
            case "formula": r.Formula = v; break;
            case "parties": r.Parties = v; break;
            case "channel": r.Channel = v; break;
            case "format": r.Format = v; break;
            case "frequency": r.Frequency = v; break;
            case "on_error": r.OnError = v; break;
            case "done_condition": r.DoneCondition = v; break;
            case "when": r.When = v; break;
            case "after": r.After = v; break;
            default: throw new ArgumentOutOfRangeException(nameof(field), field, null);
        }
    }

    /// <summary>A new kind keeps only the fields that kind has; the rest would be errors.</summary>
    public static void ChangeKind(Requirement r, string? kind)
    {
        var keep = kind is null ? [] : RequirementRules.KindFields[kind].ToHashSet();
        foreach (var (field, _) in Fields.Where(f => RequirementRules.KindFields.Values.Any(fs => fs.Contains(f.Field))))
            if (!keep.Contains(field)) Set(r, field, null);
        if (!keep.Contains("fields")) r.Fields = null;
        r.Kind = kind;
    }

    public static string KindName(string? kind) => kind is null ? "вимога" : RequirementRules.Kinds.GetValueOrDefault(kind, kind);

    public static string PriorityName(string? p) => p is null ? "" : Values.GetValueOrDefault(p, p);
}
