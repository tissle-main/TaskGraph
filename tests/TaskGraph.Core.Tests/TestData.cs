using TaskGraph.Core;
using TaskGraph.Yaml;

namespace TaskGraph.Core.Tests;

internal static class TestData
{
    public static string RoomBookingText() =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "samples", "roombooking.taskgraph.yaml"));

    public static LoadResult Load(string yaml) => TaskGraphYaml.Load(yaml);

    public static LoadResult RoomBooking() => Load(RoomBookingText());
}
