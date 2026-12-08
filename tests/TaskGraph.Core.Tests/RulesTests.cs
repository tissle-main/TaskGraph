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
    public void TasksThatNeedNothingShareStepOne()
    {
        var r = Load("""
              - id: S1
                title: One
                tasks:
                  - { id: a, title: A }
                  - { id: b, title: B }
              - id: S2
                title: Two
                tasks:
                  - { id: c, title: C }
            """);
        Assert.True(r.Success);
        Assert.Equal(1, r.Plan!.Steps);
        Assert.Equal(3, r.Plan.Width(1));
    }

    [Fact]
    public void TaskComesAfterTheProviderOfWhatItRequires()
    {
        var r = Load("""
              - id: S1
                title: One
                tasks:
                  - { id: a, title: A, provides: [x] }
                  - { id: b, title: B, provides: [y], requires: [x] }
                  - { id: c, title: C, requires: [y] }
                  - { id: d, title: D, requires: [x] }
            """);
        Assert.Equal(3, r.Plan!.Steps);
        Assert.Equal(2, r.Plan.Task("d").Step);
        Assert.Equal("b", r.Plan.Providers["y"]);
    }

    [Fact]
    public void StoryRequiresApplyToAllItsTasks()
    {
        var r = Load("""
              - id: S1
                title: One
                tasks:
                  - { id: a, title: A }
                  - { id: b, title: B, provides: [x] }
              - id: S2
                title: Two
                requires: [x]
                tasks:
                  - { id: c, title: C }
                  - { id: d, title: D }
            """);
        Assert.Equal(2, r.Plan!.Task("c").Step);
        Assert.Equal(2, r.Plan.Task("d").Step);
        Assert.Contains(r.Plan.Edges, e => e is { From: "b", Soft: false, ViaStory: true });
    }

    [Fact]
    public void SoftRequiresDoNotMoveTasks()
    {
        var r = Load("""
              - id: S
                title: S
                tasks:
                  - { id: a, title: A, provides: [x] }
                  - { id: b, title: B, soft_requires: [x] }
            """);
        Assert.Equal(1, r.Plan!.Task("b").Step);
        Assert.Contains(r.Plan.Edges, e => e is { From: "a", To: "b", Soft: true });
    }

    [Theory]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, provides: [x], requires: [y] }, { id: b, title: B, provides: [y], requires: [x] }] }", "cycle")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, requires: [zz] }] }", "no-provider")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, provides: [x] }, { id: b, title: B, provides: [x] }] }", "duplicate-provider")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, provides: [x], requires: [x] }] }", "self-ref")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, requires: [x, x] }, { id: b, title: B, provides: [x] }] }", "duplicate-ref")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, provides: ['x y'] }] }", "bad-id")]
    [InlineData("- { id: S, title: S, tasks: [] }", "required")]
    [InlineData("- { id: S, title: S, kind: epic, tasks: [{ id: a, title: A }] }", "bad-kind")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A }, { id: a, title: B }] }", "duplicate-id")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, covers: [AC-9] }] }", "unknown-acceptance")]
    [InlineData("- { id: S, title: S, acceptance: [{ id: AC-1, text: T }], tasks: [{ id: a, title: A, covers: [Z/AC-1] }] }", "unknown-acceptance")]
    [InlineData("- { id: S, title: S, acceptance: [{ id: AC-1, text: T }, { id: AC-1, text: U }], tasks: [{ id: a, title: A, covers: [AC-1] }] }", "duplicate-id")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, decisions: [D-1] }] }", "unknown-decision")]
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
    public void DurationsDatesStatusAndOldFieldsAreNotPartOfTheFormat(string field)
    {
        var r = Load($"  - {{ id: S, title: S, tasks: [{{ id: a, title: A, {field} }}] }}");
        Assert.Equal("syntax", FirstError(r));
    }

    [Fact]
    public void UnknownRequirementIsRejectedOnlyWhenRequirementsAreListed()
    {
        const string story = "  - { id: S, title: S, requirements: [R-9], tasks: [{ id: a, title: A }] }";
        Assert.True(Load(story).Success);
        Assert.Equal("unknown-requirement", FirstError(Load(story, "requirements:\n  - { id: R-1, title: One }")));
    }

    [Fact]
    public void StoriesHaveNoSoftRequires()
    {
        var r = Load("  - { id: S, title: S, soft_requires: [x], tasks: [{ id: a, title: A }] }");
        Assert.Equal("syntax", FirstError(r));
    }

    [Fact]
    public void TaskRequirementsAreCheckedAndAddedToTheStoryOnes()
    {
        const string reqs = "requirements:\n  - { id: R-1, title: One }\n  - { id: R-2, title: Two }";
        var r = Load("  - { id: S, title: S, requirements: [R-1], tasks: [{ id: a, title: A, requirements: [R-2] }] }", reqs);
        Assert.True(r.Success);
        Assert.Equal(["R-1", "R-2"], r.Plan!.RequirementsOf("a").Order().ToArray());
        Assert.Equal("unknown-requirement", FirstError(Load("  - { id: S, title: S, tasks: [{ id: a, title: A, requirements: [R-9] }] }", reqs)));
    }

    [Fact]
    public void TasksCoverCriteriaOfTheirOwnAndOtherStories()
    {
        var r = Load("""
              - id: S1
                title: One
                acceptance:
                  - { id: AC-1, text: First }
                  - { id: AC-2, text: Second }
                tasks:
                  - { id: a, title: A, covers: [AC-1] }
              - id: S2
                title: Two
                tasks:
                  - { id: b, title: B, covers: [S1/AC-2, S1/AC-1] }
            """);
        Assert.True(r.Success);
        Assert.Empty(r.Diagnostics.Warnings);
        Assert.Equal(["a", "b"], r.Plan!.CoveringTasks("S1/AC-1").Order().ToArray());
        Assert.Equal(["b"], r.Plan.CoveringTasks("S1/AC-2").ToArray());
    }

    [Fact]
    public void UncoveredCriterionIsAWarning()
    {
        var r = Load("  - { id: S, title: S, acceptance: [{ id: AC-1, text: T }], tasks: [{ id: a, title: A }] }");
        Assert.True(r.Success);
        Assert.Equal("uncovered-acceptance", r.Diagnostics.Warnings.Single().Code);
    }

    [Fact]
    public void CapabilityListCatchesUnknownNamesAndUnusedEntries()
    {
        const string stories = "  - { id: S, title: S, tasks: [{ id: a, title: A, provides: [x] }, { id: b, title: B, requires: [x, y] }, { id: c, title: C, provides: [y] }] }";
        Assert.True(Load(stories).Success);

        var r = Load(stories, "capabilities:\n  - { id: x, description: X }\n  - { id: z, description: Z }");
        Assert.Equal("unknown-capability", FirstError(r));
        Assert.Contains(r.Diagnostics.Warnings, w => w.Code == "unused-capability");
        Assert.Equal("required", FirstError(Load(stories, "capabilities:\n  - { id: x }")));
    }

    [Fact]
    public void DecisionsAreReferencedAndAnOpenOneDoesNotMoveTasks()
    {
        const string decisions = """
            decisions:
              - { id: D-1, question: "How?", options: [One, Two], owner: PO }
              - { id: D-2, question: "Why?", decision: Because }
            """;
        var r = Load("  - { id: S, title: S, tasks: [{ id: a, title: A, decisions: [D-1] }] }", decisions);
        Assert.True(r.Success);
        Assert.Equal(1, r.Plan!.Task("a").Step);
        Assert.Equal("unused-decision", r.Diagnostics.Warnings.Single().Code);
        Assert.True(r.Document!.Decisions![0].IsOpen);
        Assert.False(r.Document.Decisions[1].IsOpen);
    }

    [Fact]
    public void UnusedCapabilityIsAWarning()
    {
        var r = Load("  - { id: S, title: S, tasks: [{ id: a, title: A, provides: [x] }] }");
        Assert.True(r.Success);
        Assert.Equal("unused-provide", r.Diagnostics.Warnings.Single().Code);
    }

    [Fact]
    public void SameCapabilityHardAndSoftIsAWarning()
    {
        var r = Load("""
              - id: S
                title: S
                tasks:
                  - { id: a, title: A, provides: [x] }
                  - { id: b, title: B, requires: [x], soft_requires: [x] }
            """);
        Assert.True(r.Success);
        Assert.Equal("hard-and-soft", r.Diagnostics.Warnings.Single().Code);
    }
}
