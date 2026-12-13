using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

public class RulesTests
{
    private const string Head = """
        format: taskgraph/1
        project: { name: Test }
        """;

    private static LoadResult Load(string stories, string extra = "") => TestData.Load(Head + "\n" + extra + "\nstories:\n" + stories);

    private static string FirstError(LoadResult r) => r.Diagnostics.Errors.Select(e => e.Code).FirstOrDefault() ?? "none";

    [Fact]
    public void StoriesThatNeedNothingShareStepOne()
    {
        var r = Load("""
              - { id: S1, title: One }
              - { id: S2, title: Two }
              - { id: S3, title: Three }
            """);
        Assert.True(r.Success);
        Assert.Equal(1, r.Plan!.Steps);
        Assert.Equal(3, r.Plan.Width(1));
        Assert.True(r.Plan.Item("S1").IsStory);
    }

    [Fact]
    public void StoryComesAfterTheProviderOfWhatItRequires()
    {
        var r = Load("""
              - { id: a, title: A, provides: [x] }
              - { id: b, title: B, provides: [y], requires: [x] }
              - { id: c, title: C, requires: [y] }
              - { id: d, title: D, requires: [x] }
            """);
        Assert.Equal(3, r.Plan!.Steps);
        Assert.Equal(2, r.Plan.Item("d").Step);
        Assert.Equal("b", r.Plan.Providers["y"]);
    }

    [Fact]
    public void SeparateTaskDoesNotInheritItsStoryNeeds()
    {
        // The task exists so that others can start before the story is done.
        var r = Load("""
              - { id: S1, title: One, provides: [x] }
              - id: S2
                title: Two
                requires: [x]
                tasks:
                  - { id: t, title: T, provides: [y], done_when: Y works }
              - { id: S3, title: Three, requires: [y] }
            """);
        Assert.True(r.Success);
        Assert.Equal(2, r.Plan!.Item("S2").Step);
        Assert.Equal(1, r.Plan.Item("t").Step);
        Assert.Equal(2, r.Plan.Item("S3").Step);
        Assert.Equal(new[] { "S2", "t" }, r.Plan.Story("S2").ItemIds);
    }

    [Fact]
    public void TechnicalGroupOnlyHoldsTasks()
    {
        var r = Load("""
              - id: G
                kind: technical
                title: Group
                tasks:
                  - { id: a, title: A, provides: [x], done_when: Done }
              - { id: S, title: S, requires: [x] }
            """);
        Assert.True(r.Success);
        Assert.DoesNotContain(r.Plan!.Items, i => i.Id == "G");
        Assert.Equal(new[] { "a" }, r.Plan.Story("G").ItemIds);
        Assert.Equal(2, r.Plan.Item("S").Step);
    }

    [Fact]
    public void SoftRequiresDoNotMoveWork()
    {
        var r = Load("""
              - { id: a, title: A, provides: [x] }
              - { id: b, title: B, soft_requires: [x] }
            """);
        Assert.Equal(1, r.Plan!.Item("b").Step);
        Assert.Contains(r.Plan.Edges, e => e is { From: "a", To: "b", Soft: true });
    }

    [Theory]
    [InlineData("- { id: a, title: A, provides: [x], requires: [y] }\n  - { id: b, title: B, provides: [y], requires: [x] }", "cycle")]
    [InlineData("- { id: a, title: A, requires: [zz] }", "no-provider")]
    [InlineData("- { id: a, title: A, provides: [x], tasks: [{ id: t, title: T, provides: [x], done_when: D }] }", "duplicate-provider")]
    [InlineData("- { id: a, title: A, provides: [x], requires: [x] }", "self-ref")]
    [InlineData("- { id: a, title: A, requires: [x, x] }\n  - { id: b, title: B, provides: [x] }", "duplicate-ref")]
    [InlineData("- { id: a, title: A, provides: ['x y'] }", "bad-id")]
    [InlineData("- { id: G, title: G, kind: technical, tasks: [] }", "required")]
    [InlineData("- { id: S, title: S, steps: [''] }", "required")]
    [InlineData("- { id: S, title: S, kind: epic }", "bad-kind")]
    [InlineData("- { id: S, title: S, tasks: [{ id: S, title: T, done_when: D }] }", "duplicate-id")]
    [InlineData("- { id: G, title: G, kind: technical, provides: [x], tasks: [{ id: a, title: A, done_when: D }] }", "group-field")]
    [InlineData("- { id: G, title: G, kind: technical, steps: [Do it], tasks: [{ id: a, title: A, done_when: D }] }", "group-field")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, covers: [AC-9], done_when: D }] }", "unknown-acceptance")]
    [InlineData("- { id: S, title: S, covers: [Z/AC-1] }", "unknown-acceptance")]
    [InlineData("- { id: S, title: S, acceptance: [{ id: AC-1, text: T }], covers: [AC-1] }", "own-acceptance")]
    [InlineData("- { id: S, title: S, acceptance: [{ id: AC-1, text: T }, { id: AC-1, text: U }] }", "duplicate-id")]
    [InlineData("- { id: S, title: S, decisions: [D-1] }", "unknown-decision")]
    public void InvalidFilesAreRejected(string stories, string expectedCode)
    {
        var r = Load("  " + stories);
        Assert.False(r.Success);
        Assert.Equal(expectedCode, FirstError(r));
    }

    [Theory]
    [InlineData("estimate: 2")]
    [InlineData("due: 2026-12-08")]
    [InlineData("after: [b]")]
    [InlineData("status: done")]
    [InlineData("needs_decision: Що робити?")]
    [InlineData("done_when: Готово")]
    public void DatesStatusOldFieldsAndStoryDoneWhenAreNotPartOfTheFormat(string field)
    {
        // A story is done when its criteria and the Definition of Done hold, so it has no done_when.
        var r = Load($"  - {{ id: S, title: S, {field} }}");
        Assert.Equal("syntax", FirstError(r));
    }

    [Fact]
    public void UnknownRequirementIsRejectedOnlyWhenRequirementsAreListed()
    {
        const string story = "  - { id: S, title: S, requirements: [R-9] }";
        Assert.True(Load(story).Success);
        Assert.Equal("unknown-requirement", FirstError(Load(story, "requirements:\n  - { id: R-1, title: One }")));
    }

    [Fact]
    public void TaskRequirementsAreCheckedAndAddedToTheStoryOnes()
    {
        const string reqs = "requirements:\n  - { id: R-1, title: One }\n  - { id: R-2, title: Two }";
        var r = Load("  - { id: S, title: S, requirements: [R-1], tasks: [{ id: a, title: A, requirements: [R-2], done_when: D }] }", reqs);
        Assert.True(r.Success);
        Assert.Equal(["R-1", "R-2"], r.Plan!.RequirementsOf("a").Order().ToArray());
        Assert.Equal(["R-1"], r.Plan.RequirementsOf("S").ToArray());
        Assert.Equal("unknown-requirement", FirstError(Load("  - { id: S, title: S, tasks: [{ id: a, title: A, requirements: [R-9], done_when: D }] }", reqs)));
    }

    [Fact]
    public void StoryClosesItsOwnCriteriaAndOthersCanTakeSome()
    {
        var r = Load("""
              - id: S1
                title: One
                acceptance:
                  - { id: AC-1, text: First }
                  - { id: AC-2, text: Second }
                tasks:
                  - { id: t1, title: T, covers: [AC-1], done_when: D }
              - id: S2
                title: Two
                covers: [S1/AC-2]
            """);
        Assert.True(r.Success);
        Assert.Empty(r.Diagnostics.Warnings);
        Assert.Equal(["S1", "t1"], r.Plan!.CoveringItems("S1/AC-1").Order().ToArray());
        Assert.Equal(["S1", "S2"], r.Plan.CoveringItems("S1/AC-2").Order().ToArray());
    }

    [Fact]
    public void SeparateTaskWithoutDoneWhenIsAWarning()
    {
        var r = Load("  - { id: S, title: S, tasks: [{ id: a, title: A }] }");
        Assert.True(r.Success);
        Assert.Equal("no-done-when", r.Diagnostics.Warnings.Single().Code);
    }

    [Fact]
    public void CapabilityListCatchesUnknownNamesAndUnusedEntries()
    {
        const string stories = "  - { id: a, title: A, provides: [x] }\n  - { id: b, title: B, requires: [x, y] }\n  - { id: c, title: C, provides: [y] }";
        Assert.True(Load(stories).Success);

        var r = Load(stories, "capabilities:\n  - { id: x, description: X }\n  - { id: z, description: Z }");
        Assert.Equal("unknown-capability", FirstError(r));
        Assert.Contains(r.Diagnostics.Warnings, w => w.Code == "unused-capability");
        Assert.Equal("required", FirstError(Load(stories, "capabilities:\n  - { id: x }")));
    }

    [Fact]
    public void DecisionsAreReferencedAndAnOpenOneDoesNotMoveWork()
    {
        const string decisions = """
            decisions:
              - { id: D-1, question: "How?", options: [One, Two], owner: PO }
              - { id: D-2, question: "Why?", decision: Because }
            """;
        var r = Load("  - { id: S, title: S, decisions: [D-1] }", decisions);
        Assert.True(r.Success);
        Assert.Equal(1, r.Plan!.Item("S").Step);
        Assert.Equal("unused-decision", r.Diagnostics.Warnings.Single().Code);
        Assert.True(r.Document!.Decisions![0].IsOpen);
        Assert.False(r.Document.Decisions[1].IsOpen);
    }

    [Fact]
    public void DefinitionOfDoneIsSharedByTheProject()
    {
        var r = Load("  - { id: S, title: S }", "definition_of_done: [Тести зелені в CI]");
        Assert.True(r.Success);
        Assert.Equal(["Тести зелені в CI"], r.Document!.DefinitionOfDone!.ToArray());
    }

    [Theory]
    [InlineData("{ id: R-1, title: R, kind: epic }", "bad-kind")]
    [InlineData("{ id: R-1, title: R, kind: user, who: Користувач }", "required")]
    [InlineData("{ id: R-1, title: R, kind: nonfunctional, quality: speed, target: 1 s }", "bad-value")]
    [InlineData("{ id: R-1, title: R, kind: user, who: Користувач, can: Увійти, quality: security }", "requirement-field")]
    [InlineData("{ id: R-1, title: R, goal: Менше суперечок }", "requirement-field")]
    [InlineData("{ id: R-1, title: R, kind: constraint, text: Лише .NET, category: computation }", "bad-value")]
    [InlineData("{ id: R-1, title: R, kind: interface, parties: A → B }", "required")]
    [InlineData("{ id: R-1, title: R, kind: functional, text: Система повинна…, related: [R-9] }", "unknown-requirement")]
    [InlineData("{ id: R-1, title: R, kind: functional, text: Система повинна…, related: [R-1] }", "unknown-requirement")]
    public void RequirementKindDecidesItsFields(string requirement, string expectedCode)
    {
        var r = Load("  - { id: S, title: S, requirements: [R-1] }", "requirements:\n  - " + requirement);
        Assert.Equal(expectedCode, FirstError(r));
    }

    [Fact]
    public void EveryKindAcceptsItsTemplate()
    {
        const string reqs = """
            requirements:
              - { id: B-1, title: B, kind: business, goal: Без суперечок за кімнати, metric: Подвійні бронювання, target: "0", scope_out: Паркінг }
              - { id: U-1, title: U, kind: user, who: Користувач, can: Забронювати кімнату, conditions: Після входу }
              - { id: F-1, title: F, kind: functional, ears: event, text: "Коли…, система повинна…", verification: test, fit_criterion: Відмова }
              - { id: N-1, title: N, kind: nonfunctional, quality: performance, measure: Час, method: Тест, target: 1 с, minimum: 2 с, applies_to: Бронювання }
              - { id: C-1, title: C, kind: constraint, category: technology, text: Лише .NET, consequences: Без Java }
              - { id: R-1, title: R, kind: business_rule, category: computation, text: Сума, formula: ціна × хвилини, applies_to: Оплата }
              - { id: I-1, title: I, kind: interface, parties: A → B, channel: file, format: CSV, fields: [сума], frequency: Щодня, on_error: Порожній файл }
              - { id: T-1, title: T, kind: transition, text: Перенести, done_condition: Розбіжностей 0, when: До запуску, after: Видалити }
              - { id: G-1, title: G, priority: must, owner: PO, rationale: Бо так, source: Зустріч }
            """;
        var r = Load("  - { id: S, title: S, requirements: [U-1, F-1, N-1, R-1, I-1, T-1, G-1] }", reqs);
        Assert.True(r.Success, string.Join("\n", r.Diagnostics.Items));
        Assert.Empty(r.Diagnostics.Warnings);
    }

    [Fact]
    public void RequirementNobodyImplementsIsAWarningExceptBusinessAndConstraint()
    {
        const string reqs = """
            requirements:
              - { id: U-1, title: U, kind: user, who: Користувач, can: Увійти }
              - { id: B-1, title: B, kind: business, goal: Ціль }
              - { id: C-1, title: C, kind: constraint, text: Лише .NET }
            """;
        var r = Load("  - { id: S, title: S }", reqs);
        Assert.True(r.Success);
        var w = r.Diagnostics.Warnings.Single();
        Assert.Equal("unimplemented-requirement", w.Code);
        Assert.Equal("requirements[0]", w.Path);
    }

    [Fact]
    public void UnusedCapabilityIsAWarning()
    {
        var r = Load("  - { id: S, title: S, provides: [x] }");
        Assert.True(r.Success);
        Assert.Equal("unused-provide", r.Diagnostics.Warnings.Single().Code);
    }

    [Fact]
    public void SameCapabilityHardAndSoftIsAWarning()
    {
        var r = Load("""
              - { id: a, title: A, provides: [x] }
              - { id: b, title: B, requires: [x], soft_requires: [x] }
            """);
        Assert.True(r.Success);
        Assert.Equal("hard-and-soft", r.Diagnostics.Warnings.Single().Code);
    }
}
