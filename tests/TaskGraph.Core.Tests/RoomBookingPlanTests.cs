using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

/// <summary>
/// The RoomBooking sample, grouped by User Stories and ordered by dependencies only:
/// 9 steps, 15 tasks in parallel at step 4.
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
    public void StoriesStartAfterTheFoundationAndCheckComesLast()
    {
        Assert.Equal(3, P.Story("BASE").LastStep);
        Assert.All(P.Stories.Where(s => s.Id != "BASE"), s => Assert.True(s.FirstStep >= 4, s.Id));
        Assert.Equal(8, P.Stories.Where(s => s.Id != "CHECK").Max(s => s.LastStep));
        Assert.Equal((9, 9), (P.Story("CHECK").FirstStep, P.Story("CHECK").LastStep));
    }

    [Fact]
    public void StepFourIsTheWidest()
    {
        var widths = Enumerable.Range(1, P.Steps).Select(P.Width).ToArray();
        Assert.Equal(new[] { 1, 5, 1, 15, 13, 10, 4, 1, 3 }, widths);
        Assert.Equal(P.Tasks.Count, widths.Sum());
    }

    [Theory]
    [InlineData("T-01.1", 1)]
    [InlineData("T-03.1", 2)]
    [InlineData("A-1.1", 4)]
    [InlineData("E-1.1", 4)]
    [InlineData("A-4.1", 6)]
    [InlineData("C-3.3", 8)]
    [InlineData("F-1.3", 9)]
    public void TaskStep(string id, int step) => Assert.Equal(step, P.Task(id).Step);

    [Fact]
    public void SharedTasksFanOut()
    {
        Assert.Equal(8, P.Edges.Count(e => e.From == "T-02.2" && !e.Soft && !e.ViaStory));
        Assert.Equal(11, P.Edges.Count(e => e.From == "T-04.1" && !e.Soft && !e.ViaStory));
    }

    [Fact]
    public void StoryLevelDependencyIsOneArrowMarkedViaStory()
    {
        var e = P.Edges.Single(e => e.To == "A-1.1");
        Assert.Equal(("T-02.2", false, true), (e.From, e.Soft, e.ViaStory));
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
