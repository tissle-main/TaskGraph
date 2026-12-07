using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

/// <summary>
/// The RoomBooking sample must reproduce the hand-made plan in Tasks.md:
/// 17 units, milestones at 4 / 14 / 17, critical path stage 0 → stream B → F-1,
/// stream float C 1, A 2, D 3, E 4.
/// </summary>
public class RoomBookingScheduleTests
{
    private static readonly Schedule S = Loaded();

    private static Schedule Loaded()
    {
        var r = TestData.RoomBooking();
        Assert.True(r.Success, string.Join("\n", r.Diagnostics.Items));
        return r.Schedule!;
    }

    [Fact]
    public void LoadsWithoutWarnings() => Assert.Empty(TestData.RoomBooking().Diagnostics.Items);

    [Fact]
    public void PlanTakes17Units() => Assert.Equal(17m, S.End);

    [Fact]
    public void MilestonesMatchThePlan()
    {
        Assert.Equal(4m, S.Milestones.Single(m => m.Id == "M1").At);
        Assert.Equal(14m, S.Milestones.Single(m => m.Id == "M2").At);
        Assert.Equal(17m, S.Milestones.Single(m => m.Id == "M3").At);
    }

    [Fact]
    public void CriticalPathIsStageZeroThenStreamBThenF1()
    {
        var critical = S.Tasks.Where(t => t.IsCritical).Select(t => t.Id).Order().ToArray();
        Assert.Equal(new[] { "B-1", "B-2", "B-3", "B-4", "B-5", "B-6", "F-1", "T-01", "T-02", "T-03" }, critical);
    }

    [Theory]
    [InlineData("A", 2)]
    [InlineData("B", 0)]
    [InlineData("C", 1)]
    [InlineData("D", 3)]
    [InlineData("E", 4)]
    [InlineData("base-3", 1)]
    public void LaneFloatMatchesThePlan(string lane, int expected) => Assert.Equal(expected, S.LaneFloat(lane));

    [Fact]
    public void HalfUnitEstimatesKeepTheirPlace()
    {
        Assert.Equal((5m, 5.5m), (S.Unit("A-1.2").Start, S.Unit("A-1.2").End));
        Assert.Equal((5.5m, 6.5m), (S.Unit("B-2.2").Start, S.Unit("B-2.2").End));
    }

    [Fact]
    public void SharedSubtasksFanOut()
    {
        Assert.Equal(8, S.Edges.Count(e => e.From == "T-02.2" && !e.Soft));
        Assert.Equal(11, S.Edges.Count(e => e.From == "T-04.1" && !e.Soft));
    }

    [Fact]
    public void SoftDependencyDoesNotDelayTheStart()
    {
        Assert.Contains(S.Edges, e => e is { From: "A-4.1", To: "E-1.1", Soft: true });
        Assert.Equal(4m, S.Unit("E-1.1").Start);
        Assert.True(S.Unit("A-4.1").Start > S.Unit("E-1.1").Start);
    }

    [Fact]
    public void UpstreamOfB22ReachesStageZero()
    {
        var up = S.Upstream("B-2.2");
        Assert.Contains("B-2.1", up);
        Assert.Contains("T-02.2", up);
        Assert.Contains("T-01.1", up);
        Assert.DoesNotContain("A-1.2", up); // soft only
    }

    [Fact]
    public void DownstreamOfT022CoversFiveStreams()
    {
        var lanes = S.Downstream("T-02.2").Select(id => S.Unit(id).LaneId).ToHashSet();
        Assert.Superset(new HashSet<string> { "B", "C", "D", "E" }, lanes);
    }
}
