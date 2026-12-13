using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

/// <summary>
/// The RoomBooking sample: every User Story is one piece of work with steps; separate tasks only in
/// technical groups (BASE, PAY, MAIL, OPS, CHECK) and E-2.1, which other stories need before US-17 is done.
/// Order is derived from provides/requires: 40 work items, 8 steps, 12 items in parallel at step 5.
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
        Assert.Equal(new[] { 1, 5, 8, 10, 12, 2, 1, 1 }, widths);
        Assert.Equal(40, P.Items.Count);
        Assert.Equal(P.Items.Count, widths.Sum());
    }

    [Theory]
    [InlineData("T-01.1", 1)]
    [InlineData("T-03.1", 2)]
    [InlineData("US-01", 3)]
    [InlineData("US-02", 4)]
    [InlineData("US-08", 4)]
    [InlineData("US-11", 5)]
    [InlineData("US-13", 7)]
    [InlineData("F-1.2", 5)]
    [InlineData("F-1.1", 8)]
    public void ItemStep(string id, int step) => Assert.Equal(step, P.Item(id).Step);

    [Fact]
    public void StoriesAreWorkItemsAndGroupsAreNot()
    {
        Assert.True(P.Item("US-08").IsStory);
        Assert.False(P.Item("E-2.1").IsStory);
        Assert.DoesNotContain(P.Items, i => i.Id is "BASE" or "PAY" or "CHECK");
        Assert.Equal(new[] { "US-17", "E-2.1" }, P.Story("US-17").ItemIds);
    }

    [Fact]
    public void StoriesStartAsSoonAsWhatTheyNeedExists()
    {
        // Stories need only the data model and API contracts, not the whole foundation.
        Assert.Equal(3, P.Story("US-01").FirstStep);
        Assert.Equal(3, P.Story("BASE").LastStep);
        Assert.Equal(3, P.Item("T-02.2").Step);
    }

    [Fact]
    public void SeparateTaskLetsOthersStartBeforeItsStoryIsDone()
    {
        // US-18 needs the audit log, which E-2.1 gives; it does not wait for the rest of US-17.
        Assert.Contains("E-2.1", P.Upstream("US-18"));
        Assert.DoesNotContain("US-17", P.Upstream("US-18"));
        Assert.True(P.Item("E-2.1").Step < P.Item("US-17").Step);
    }

    [Fact]
    public void EveryCapabilityHasOneProvider()
    {
        Assert.Equal("T-04.1", P.Providers["audit-port"]);
        Assert.Equal("US-08", P.Providers["booking-create"]);
        Assert.Equal(new[] { "E-2.1", "US-02", "US-08", "US-09", "US-15" }, P.Consumers("audit-port").Order().ToArray());
    }

    [Fact]
    public void SharedWorkFansOut()
    {
        Assert.Equal(25, P.Edges.Count(e => e.From == "T-02.1" && !e.Soft));
        Assert.Equal(11, P.Edges.Count(e => e.From == "T-04.1" && !e.Soft));
        Assert.Equal(7, P.Edges.Count(e => e.From == "T-02.2" && !e.Soft));
    }

    [Fact]
    public void ArrowCarriesWhatFlowsAlongIt()
    {
        var e = P.Edges.Single(e => e is { From: "T-02.2", To: "D-1.1" });
        Assert.Equal(new[] { "mail-outbox" }, e.Capabilities);
        var us08 = P.Edges.Single(e => e is { From: "T-04.1", To: "US-08" });
        Assert.Equal(new[] { "audit-port", "clock", "mail-port" }, us08.Capabilities.Order().ToArray());
    }

    [Fact]
    public void SoftNeedDoesNotMoveAnItem()
    {
        Assert.Contains(P.Edges, e => e is { From: "US-15", To: "US-16", Soft: true });
        Assert.True(P.Item("US-16").Step < P.Item("US-15").Step);
    }

    [Fact]
    public void UpstreamOfUS08()
    {
        Assert.Equal(new[] { "T-01.1", "T-02.1", "T-02.2", "T-03.1", "T-04.1" }, P.Upstream("US-08").Order().ToArray());
        Assert.DoesNotContain("US-02", P.Upstream("US-08")); // session is a soft need
    }

    [Fact]
    public void SessionIsASoftNeedOfTheStoriesThatServeAUser()
    {
        var consumers = P.Edges.Where(e => e is { From: "US-02", Soft: true }).Select(e => e.To).Order().ToArray();
        Assert.Equal(new[] { "US-06", "US-07", "US-08", "US-09", "US-10", "US-11", "US-19" }, consumers);
    }

    [Fact]
    public void StoriesCloseTheirOwnCriteriaAndSharedWorkClosesSeveral()
    {
        Assert.Equal(new[] { "US-08" }, P.CoveringItems("US-08/AC-3").ToArray());
        Assert.Equal(new[] { "F-1.2", "US-08" }, P.CoveringItems("US-08/AC-7").Order().ToArray());
        Assert.Equal(new[] { "C-1.2", "C-3.1", "US-11" }, P.CoveringItems("US-11/AC-4").Order().ToArray());
        Assert.Equal(new[] { "US-09", "US-13", "US-14" }, P.CoveringItems("US-14/AC-1").Order().ToArray());
    }

    [Fact]
    public void OpenDecisionsAndWhoWaitsForThem()
    {
        var doc = TestData.RoomBooking().Document!;
        Assert.Equal(5, doc.Decisions!.Count(d => d.IsOpen));
        var waiting = P.Items.Where(i => i.Source.Decisions?.Contains("DEC-02") == true).Select(i => i.Id).Order().ToArray();
        Assert.Equal(new[] { "D-1.3", "US-08" }, waiting);
    }

    [Fact]
    public void StoriesHaveStepsAndTheProjectHasADefinitionOfDone()
    {
        var doc = TestData.RoomBooking().Document!;
        Assert.All(doc.Stories!.Where(s => !s.IsTechnical), s => Assert.True(s.Steps is { Count: > 0 }, s.Id));
        Assert.True(doc.DefinitionOfDone is { Count: > 0 });
    }

    [Fact]
    public void RequirementsHaveKindsAndEveryOneIsImplemented()
    {
        var reqs = TestData.RoomBooking().Document!.Requirements!;
        Assert.Equal(34, reqs.Count);
        Assert.All(reqs, r => Assert.True(r.Kind is not null, r.Id));
        Assert.Equal(13, reqs.Count(r => r.Kind == Requirement.User));
        Assert.Equal(9, reqs.Count(r => r.Kind == Requirement.NonFunctional));
        var nfr7 = reqs.Single(r => r.Id == "NFR-007");
        Assert.Equal(("performance", "Не довше 1 с"), (nfr7.Quality, nfr7.Target));
        Assert.Equal("unwanted", reqs.Single(r => r.Id == "REQ-017").Ears);
        // LoadsWithoutWarnings above also means no unimplemented-requirement.
    }

    [Fact]
    public void TechnicalTasksCarryTheirOwnRequirements()
    {
        Assert.Equal(new[] { "NFR-007" }, P.RequirementsOf("F-1.2").ToArray());
        Assert.Equal(new[] { "REQ-024", "REQ-025" }, P.RequirementsOf("E-2.1").Order().ToArray());
    }
}
