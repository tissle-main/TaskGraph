using TaskGraph.Core;
using TaskGraph.Yaml;

namespace TaskGraph.Core.Tests;

public class YamlWriterTests
{
    [Fact]
    public void RoomBookingSurvivesTheRoundTrip()
    {
        var original = TestData.RoomBooking().Document!;
        var yaml = TaskGraphYamlWriter.Write(original);
        var again = TestData.Load(yaml);
        Assert.Empty(again.Diagnostics.Items);
        Assert.Equal(TaskGraphJson.Write(original), TaskGraphJson.Write(again.Document!));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("10:00–11:00")]
    [InlineData("true")]
    [InlineData("No")]
    [InlineData("null")]
    [InlineData("a: b")]
    [InlineData("x # y")]
    [InlineData("[a]")]
    [InlineData("- item")]
    [InlineData(" leading")]
    [InlineData("пов'язані \"лапки\" і \\ слеш")]
    [InlineData("два\nрядки")]
    [InlineData("")]
    public void StringsThatLookLikeSomethingElseStayStrings(string text)
    {
        var doc = new TaskGraphDocument
        {
            Format = TaskGraphDocument.CurrentFormat,
            Project = new ProjectInfo { Name = "P", Description = text },
            Stories = [new Story { Id = "S", Title = "S", Steps = [text.Length == 0 ? "x" : text] }],
        };
        var again = TestData.Load(TaskGraphYamlWriter.Write(doc));
        Assert.Equal(text, again.Document!.Project!.Description);
        Assert.Equal(text.Length == 0 ? "x" : text, again.Document.Stories![0].Steps![0]);
    }

    [Fact]
    public void WritesStoriesInReadingOrder()
    {
        var yaml = TaskGraphYamlWriter.Write(TestData.RoomBooking().Document!);
        var us08 = yaml[yaml.IndexOf("  - id: US-08", StringComparison.Ordinal)..];
        Assert.True(us08.IndexOf("title:", StringComparison.Ordinal) < us08.IndexOf("acceptance:", StringComparison.Ordinal));
        Assert.True(us08.IndexOf("provides:", StringComparison.Ordinal) < us08.IndexOf("steps:", StringComparison.Ordinal));
        Assert.Contains("    soft_requires: [session]", us08);
    }
}
