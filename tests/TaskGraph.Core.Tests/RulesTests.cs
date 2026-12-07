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
    public void TasksWithoutDependenciesShareStepOne()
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
    public void StepIsOneMoreThanTheLatestDependency()
    {
        var r = Load("""
              - id: S1
                title: One
                tasks:
                  - { id: a, title: A }
                  - { id: b, title: B, after: [a] }
                  - { id: c, title: C, after: [b] }
                  - { id: d, title: D, after: [a] }
            """);
        Assert.Equal(3, r.Plan!.Steps);
        Assert.Equal(2, r.Plan.Task("d").Step);
        Assert.Equal(1, r.Plan.Task("d").Slack);
        Assert.True(r.Plan.Task("c").IsCritical);
    }

    [Fact]
    public void AfterOnAStoryAppliesToAllItsTasks()
    {
        var r = Load("""
              - id: S1
                title: One
                tasks:
                  - { id: a, title: A }
                  - { id: b, title: B, after: [a] }
              - id: S2
                title: Two
                after: [S1]
                tasks:
                  - { id: c, title: C }
                  - { id: d, title: D }
            """);
        Assert.Equal(3, r.Plan!.Task("c").Step);
        Assert.Equal(3, r.Plan.Task("d").Step);
        Assert.Contains(r.Plan.Edges, e => e is { From: "b", To: "c", Soft: false });
    }

    [Fact]
    public void MilestoneSitsAfterItsLatestDependency()
    {
        var r = Load("""
              - id: S1
                title: One
                tasks:
                  - { id: a, title: A }
                  - { id: b, title: B, after: [a] }
              - id: S2
                title: Two
                after: [M]
                tasks:
                  - { id: c, title: C }
            """, "milestones:\n  - { id: M, title: Done, after: [S1] }");
        Assert.Equal(2, r.Plan!.Milestones[0].AfterStep);
        Assert.Equal(3, r.Plan.Task("c").Step);
    }

    [Theory]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, after: [b] }, { id: b, title: B, after: [a] }] }", "cycle")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, after: [zz] }] }", "unknown-ref")]
    [InlineData("- { id: S, title: S, tasks: [] }", "required")]
    [InlineData("- { id: S, title: S, kind: epic, tasks: [{ id: a, title: A }] }", "bad-kind")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A }, { id: a, title: B }] }", "duplicate-id")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, after: [a] }] }", "self-ref")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, after: [S] }] }", "parent-ref")]
    [InlineData("- { id: S, title: S, tasks: [{ id: a, title: A, status: started }] }", "bad-status")]
    [InlineData("- { id: 'S 1', title: S, tasks: [{ id: a, title: A }] }", "bad-id")]
    public void InvalidFilesAreRejected(string stories, string expectedCode)
    {
        var r = Load("  " + stories);
        Assert.False(r.Success);
        Assert.Equal(expectedCode, FirstError(r));
    }

    [Theory]
    [InlineData("estimate: 2")]
    [InlineData("due: 2026-12-08")]
    public void DurationsAndDatesAreNotPartOfTheFormat(string field)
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
    public void SameIdInAfterAndSoftAfterIsAWarning()
    {
        var r = Load("""
              - id: S
                title: S
                tasks:
                  - { id: a, title: A }
                  - { id: b, title: B, after: [a], soft_after: [a] }
            """);
        Assert.True(r.Success);
        Assert.Equal("hard-and-soft", r.Diagnostics.Warnings.Single().Code);
    }
}
