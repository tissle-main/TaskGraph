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

    public static string KindName(string? kind) => kind is null ? "вимога" : RequirementRules.Kinds.GetValueOrDefault(kind, kind);

    public static string PriorityName(string? p) => p is null ? "" : Values.GetValueOrDefault(p, p);
}
