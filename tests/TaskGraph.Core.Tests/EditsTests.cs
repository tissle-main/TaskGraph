using TaskGraph.Core;

namespace TaskGraph.Core.Tests;

public class EditsTests
{
    private static TaskGraphDocument Doc() => TestData.RoomBooking().Document!;

    private static void Valid(TaskGraphDocument doc)
    {
        var r = TaskGraphLoader.FromJson(TaskGraphJson.Write(doc));
        Assert.Empty(r.Diagnostics.Errors);
    }

    [Fact]
    public void RenamingARequirementRenamesItsReferences()
    {
        var doc = Doc();
        DocumentEdits.RenameRequirement(doc, "REQ-001", "REQ-100");
        Valid(doc);
        Assert.Contains("REQ-100", doc.Stories!.Single(s => s.Id == "US-01").Requirements!);
        Assert.Contains("REQ-100", doc.Requirements!.Single(r => r.Id == "REQ-021").Related!);
    }

    [Fact]
    public void RenamingACapabilityRenamesProvidersAndConsumers()
    {
        var doc = Doc();
        DocumentEdits.RenameCapability(doc, "session", "user-session");
        Valid(doc);
        Assert.Contains("user-session", doc.Stories!.Single(s => s.Id == "US-02").Provides!);
        Assert.Contains("user-session", doc.Stories!.Single(s => s.Id == "US-08").SoftRequires!);
    }

    [Fact]
    public void RenamingAStoryKeepsCriteriaReferencesOfOthers()
    {
        var doc = Doc();
        DocumentEdits.RenameItem(doc, "US-08", "US-80");
        Valid(doc);
        var f12 = doc.Stories!.SelectMany(s => s.Tasks ?? []).Single(t => t.Id == "F-1.2");
        Assert.Contains("US-80/AC-7", f12.Covers!);
    }

    [Fact]
    public void RenamingACriterionFollowsBothForms()
    {
        var doc = Doc();
        var us11 = doc.Stories!.Single(s => s.Id == "US-11");
        DocumentEdits.RenameCriterion(doc, us11, "AC-4", "AC-40");
        Valid(doc);
        var c12 = doc.Stories!.SelectMany(s => s.Tasks ?? []).Single(t => t.Id == "C-1.2");
        Assert.Contains("US-11/AC-40", c12.Covers!);
    }

    [Fact]
    public void RenamingADecisionRenamesWhoWaits()
    {
        var doc = Doc();
        DocumentEdits.RenameDecision(doc, "DEC-02", "DEC-20");
        Valid(doc);
        Assert.Contains("DEC-20", doc.Stories!.Single(s => s.Id == "US-08").Decisions!);
    }

    [Fact]
    public void NextIdSkipsTakenOnes() =>
        Assert.Equal("REQ-003", DocumentEdits.NextId(["REQ-001", "REQ-002", null], "REQ-"));
}
