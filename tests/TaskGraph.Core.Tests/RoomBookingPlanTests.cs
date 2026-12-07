using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

/// <summary>
/// The RoomBooking sample, grouped by User Stories and ordered by dependencies only:
/// 9 steps, M1 after step 3, M2 after step 8, 15 tasks in parallel at step 4,
/// and the longest chain runs through payment (US-11 → US-12 → US-13).
/// </summary>
public class RoomBookingPlanTests
{
    private static readonly Plan P = Loaded();

    private static Plan Loaded()
    {
        var r = TestData.RoomBooking();
        Assert.True(r.Success, string.Join("\n", r.Diagnostics.Items));
        return r.Plan!;
    }

    [Fact]
    public void LoadsWithoutWarnings() => Assert.Empty(TestData.RoomBooking().Diagnostics.Items);

    [Fact]
    public void PlanHasNineSteps() => Assert.Equal(9, P.Steps);

    [Fact]
    public void MilestonesSitAfterTheirSteps()
    {
        Assert.Equal(3, P.Milestones.Single(m => m.Id == "M1").AfterStep);
        Assert.Equal(8, P.Milestones.Single(m => m.Id == "M2").AfterStep);
    }

    [Fact]
    public void LongestChainRunsThroughPayment()
    {
        var critical = P.Tasks.Where(t => t.IsCritical).Select(t => t.Id).ToArray();
        Assert.Equal(new[] { "T-01.1", "T-02.1", "T-02.2", "C-1.1", "C-1.3", "C-3.1", "C-3.2", "C-3.3", "F-1.1", "F-1.2", "F-1.3" }, critical);
        var stories = P.Stories.Where(s => s.IsCritical).Select(s => s.Id).ToArray();
        Assert.Equal(new[] { "BASE", "US-11", "US-12", "US-13", "CHECK" }, stories);
    }

    [Fact]
    public void StepFourIsTheWidest()
    {
        var widths = Enumerable.Range(1, P.Steps).Select(P.Width).ToArray();
        Assert.Equal(new[] { 1, 5, 1, 15, 13, 10, 4, 1, 3 }, widths);
        Assert.Equal(P.Tasks.Count, widths.Sum());
    }

    [Theory]
    [InlineData("T-01.1", 1, 0)]
    [InlineData("T-03.1", 2, 1)]
    [InlineData("A-1.1", 4, 1)]
    [InlineData("B-2.1", 4, 2)]
    [InlineData("E-1.1", 4, 3)]
    [InlineData("A-4.1", 6, 2)]
    [InlineData("F-1.3", 9, 0)]
    public void StepAndSlack(string id, int step, int slack)
    {
        Assert.Equal(step, P.Task(id).Step);
        Assert.Equal(slack, P.Task(id).Slack);
    }

    [Fact]
    public void SharedTasksFanOut()
    {
        Assert.Equal(8, P.Edges.Count(e => e.From == "T-02.2" && !e.Soft));
        Assert.Equal(11, P.Edges.Count(e => e.From == "T-04.1" && !e.Soft));
    }

    [Fact]
    public void SoftDependencyDoesNotMoveATask()
    {
        Assert.Contains(P.Edges, e => e is { From: "A-4.1", To: "E-1.1", Soft: true });
        Assert.True(P.Task("E-1.1").Step < P.Task("A-4.1").Step);
    }

    [Fact]
    public void UpstreamOfB22ReachesTheFoundation()
    {
        var up = P.Upstream("B-2.2");
        Assert.Contains("B-2.1", up);
        Assert.Contains("T-02.2", up);
        Assert.Contains("T-01.1", up);
        Assert.DoesNotContain("A-1.2", up); // soft only
    }

    [Fact]
    public void StoriesSpanTheirTasks()
    {
        var us08 = P.Story("US-08");
        Assert.Equal((4, 6), (us08.FirstStep, us08.LastStep));
        Assert.False(us08.IsTechnical);
        Assert.True(P.Story("BASE").IsTechnical);
    }
}
