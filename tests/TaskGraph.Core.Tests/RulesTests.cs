using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

public class RulesTests
{
    private const string Head = """
        format: taskgraph/1
        project: { name: Test }
        lanes:
          - { id: L1, name: One }
          - { id: L2, name: Two }
        """;

    private static LoadResult Load(string tasks, string extra = "") => TestData.Load(Head + "\n" + extra + "\ntasks:\n" + tasks);

    private static string FirstError(LoadResult r) => r.Diagnostics.Errors.Select(e => e.Code).FirstOrDefault() ?? "none";

    [Fact]
    public void MissingEstimateCountsAsOne()
    {
        var r = Load("""
              - { id: a, title: A, lane: L1 }
              - { id: b, title: B, lane: L1 }
            """);
        Assert.True(r.Success);
        Assert.Equal(2m, r.Schedule!.End);
    }

    [Fact]
    public void LaneOrderIsSequentialAndLanesRunInParallel()
    {
        var r = Load("""
              - { id: a, title: A, lane: L1, estimate: 2 }
              - { id: b, title: B, lane: L1, estimate: 1 }
              - { id: c, title: C, lane: L2, estimate: 1 }
            """);
        Assert.Equal(2m, r.Schedule!.Unit("b").Start);
        Assert.Equal(0m, r.Schedule.Unit("c").Start);
        Assert.Equal(2m, r.Schedule.Unit("c").Float);
    }

    [Fact]
    public void AfterOnATaskDelaysAllItsSubtasks()
    {
        var r = Load("""
              - { id: a, title: A, lane: L1, estimate: 3 }
              - id: b
                title: B
                lane: L2
                after: [a]
                subtasks:
                  - { id: b1, title: B1 }
                  - { id: b2, title: B2 }
            """);
        Assert.Equal(3m, r.Schedule!.Unit("b1").Start);
        Assert.Equal(5m, r.Schedule.End);
    }

    [Fact]
    public void MilestoneSitsAtItsLatestDependency()
    {
        var r = Load("""
              - { id: a, title: A, lane: L1, estimate: 3 }
              - { id: b, title: B, lane: L2, estimate: 1 }
              - { id: c, title: C, lane: L2, after: [M] }
            """, "milestones:\n  - { id: M, title: Done, after: [a, b] }");
        Assert.Equal(3m, r.Schedule!.Milestones[0].At);
        Assert.Equal(3m, r.Schedule.Unit("c").Start);
    }

    [Theory]
    [InlineData("- { id: a, title: A, lane: L1, after: [b] }\n  - { id: b, title: B, lane: L2, after: [a] }", "cycle")]
    [InlineData("- { id: a, title: A, lane: L1, after: [zz] }", "unknown-ref")]
    [InlineData("- { id: a, title: A, lane: Q }", "unknown-lane")]
    [InlineData("- { id: a, title: A, lane: L1, estimate: 0.3 }", "bad-estimate")]
    [InlineData("- { id: a, title: A, lane: L1, estimate: 2, subtasks: [{ id: s, title: S }] }", "estimate-with-subtasks")]
    [InlineData("- { id: a, title: A, lane: L1 }\n  - { id: a, title: B, lane: L1 }", "duplicate-id")]
    [InlineData("- { id: a, title: A, lane: L1, after: [a] }", "self-ref")]
    [InlineData("- { id: a, title: A, lane: L1, subtasks: [{ id: s, title: S, after: [a] }] }", "parent-ref")]
    [InlineData("- { id: a, title: A, lane: L1, status: started }", "bad-status")]
    [InlineData("- { id: 'a b', title: A, lane: L1 }", "bad-id")]
    public void InvalidFilesAreRejected(string tasks, string expectedCode)
    {
        var r = Load("  " + tasks);
        Assert.False(r.Success);
        Assert.Equal(expectedCode, FirstError(r));
    }

    [Fact]
    public void LaneOrderCanCloseACycle()
    {
        // b waits for c, but c comes after b in lane L1.
        var r = Load("""
              - { id: b, title: B, lane: L1, after: [c] }
              - { id: c, title: C, lane: L1 }
            """);
        Assert.Equal("cycle", FirstError(r));
    }

    [Fact]
    public void DatesAreNotPartOfTheFormat()
    {
        var r = Load("  - { id: a, title: A, lane: L1, start: 2026-12-08 }");
        Assert.Equal("syntax", FirstError(r));
    }

    [Fact]
    public void UnknownRequirementIsRejectedOnlyWhenRequirementsAreListed()
    {
        Assert.True(Load("  - { id: a, title: A, lane: L1, requirements: [R-1] }").Success);
        var r = Load("  - { id: a, title: A, lane: L1, requirements: [R-9] }", "requirements:\n  - { id: R-1, title: One }");
        Assert.Equal("unknown-requirement", FirstError(r));
    }

    [Fact]
    public void SameIdInAfterAndSoftAfterIsAWarning()
    {
        var r = Load("""
              - { id: a, title: A, lane: L1 }
              - { id: b, title: B, lane: L2, after: [a], soft_after: [a] }
            """);
        Assert.True(r.Success);
        Assert.Equal("hard-and-soft", r.Diagnostics.Warnings.Single().Code);
    }
}
