using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

/// <summary>
/// The RoomBooking sample, grouped by User Stories, with order derived from provides/requires:
/// 8 steps, 16 tasks in parallel at step 5.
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
    public void PlanHasEightSteps() => Assert.Equal(8, P.Steps);

    [Fact]
    public void StepWidths()
    {
        var widths = Enumerable.Range(1, P.Steps).Select(P.Width).ToArray();
        Assert.Equal(new[] { 1, 5, 11, 13, 16, 5, 1, 1 }, widths);
        Assert.Equal(P.Tasks.Count, widths.Sum());
    }

    [Theory]
    [InlineData("T-01.1", 1)]
    [InlineData("T-03.1", 2)]
    [InlineData("A-1.1", 3)]
    [InlineData("A-1.2", 4)]
    [InlineData("A-4.1", 5)]
    [InlineData("C-3.3", 7)]
    [InlineData("F-1.2", 5)]
    [InlineData("F-1.1", 8)]
    public void TaskStep(string id, int step) => Assert.Equal(step, P.Task(id).Step);

    [Fact]
    public void StoriesStartAsSoonAsWhatTheyNeedExists()
    {
        // Stories need only the data model and API contracts, not the whole foundation.
        Assert.Equal(3, P.Story("US-01").FirstStep);
        Assert.Equal(3, P.Story("BASE").LastStep);
        Assert.True(P.Task("T-02.2").Step == 3);
    }

    [Fact]
    public void EveryCapabilityHasOneProvider()
    {
        Assert.Equal("T-04.1", P.Providers["audit-port"]);
        Assert.Equal(new[] { "A-1.2", "A-4.1", "B-2.4", "B-4.1", "E-2.1" }, P.Consumers("audit-port").Order().ToArray());
    }

    [Fact]
    public void SharedTasksFanOut()
    {
        Assert.Equal(15, P.Edges.Count(e => e.From == "T-04.1" && !e.Soft && !e.ViaStory));
        Assert.Equal(8, P.Edges.Count(e => e.From == "T-02.2" && !e.Soft && !e.ViaStory));
    }

    [Fact]
    public void ArrowCarriesWhatFlowsAlongIt()
    {
        var e = P.Edges.Single(e => e is { From: "T-02.2", To: "D-1.1" });
        Assert.Equal(new[] { "mail-outbox" }, e.Capabilities);
        var b24 = P.Edges.Single(e => e is { From: "T-04.1", To: "B-2.4" });
        Assert.Equal(new[] { "audit-port", "mail-port" }, b24.Capabilities.Order().ToArray());
    }

    [Fact]
    public void SoftNeedDoesNotMoveATask()
    {
        Assert.Contains(P.Edges, e => e is { From: "A-4.1", To: "E-1.1", Soft: true });
        Assert.True(P.Task("E-1.1").Step < P.Task("A-4.1").Step);
    }

    [Fact]
    public void UpstreamOfB22()
    {
        Assert.Equal(new[] { "B-2.1", "T-01.1", "T-02.1", "T-02.2", "T-03.1" }, P.Upstream("B-2.2").Order().ToArray());
        Assert.DoesNotContain("A-1.2", P.Upstream("B-2.2")); // session is a soft need, and only of B-2.4
    }

    [Fact]
    public void SessionIsASoftNeedOfTheTasksThatServeAUser()
    {
        var consumers = P.Edges.Where(e => e is { From: "A-1.2", Soft: true }).Select(e => e.To).Order().ToArray();
        Assert.Equal(new[] { "B-1.1", "B-2.4", "B-3.1", "B-4.1", "B-5.1", "C-2.1", "E-3.3" }, consumers);
    }

    [Fact]
    public void SharedChecksCoverCriteriaOfSeveralStories()
    {
        Assert.Equal(new[] { "F-1.2" }, P.CoveringTasks("US-08/AC-7").ToArray());
        Assert.Equal(new[] { "B-4.2", "C-3.3" }, P.CoveringTasks("US-14/AC-1").Order().ToArray());
        Assert.Equal(new[] { "B-2.4", "B-6.1", "B-6.2" }, P.CoveringTasks("US-08/AC-6").Order().ToArray());
    }

    [Fact]
    public void OpenDecisionsAndWhoWaitsForThem()
    {
        var doc = TestData.RoomBooking().Document!;
        Assert.Equal(5, doc.Decisions!.Count(d => d.IsOpen));
        var waiting = doc.Stories!.SelectMany(s => s.Tasks!).Where(t => t.Decisions?.Contains("DEC-02") == true).Select(t => t.Id).Order().ToArray();
        Assert.Equal(new[] { "B-6.1", "D-1.3" }, waiting);
    }

    [Fact]
    public void TechnicalTasksCarryTheirOwnRequirements()
    {
        Assert.Equal(new[] { "NFR-007" }, P.RequirementsOf("F-1.2").ToArray());
        Assert.Equal(new[] { "NFR-009" }, P.RequirementsOf("F-1.3").ToArray());
    }
}
