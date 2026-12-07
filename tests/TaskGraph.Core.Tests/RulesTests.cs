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
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, status: started }] }", "bad-status")]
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
    public void DurationsDatesAndAfterAreNotPartOfTheFormat(string field)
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
