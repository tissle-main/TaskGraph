namespace TaskGraph.Core;

// The file format taskgraph/1 as plain DTOs. Field names map to snake_case (see TaskGraphJson).
// Nothing here is computed: schedules live in Schedule.

public sealed class TaskGraphDocument
{
    public string? Format { get; set; }
    public ProjectInfo? Project { get; set; }
    public string? Units { get; set; }
    public List<Lane>? Lanes { get; set; }
    public List<Requirement>? Requirements { get; set; }
    public List<Milestone>? Milestones { get; set; }
    public List<TaskItem>? Tasks { get; set; }

    public const string CurrentFormat = "taskgraph/1";
}

public sealed class ProjectInfo
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}

public sealed class Lane
{
    public string? Id { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
}

public sealed class Requirement
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Source { get; set; }
}

public sealed class Milestone
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public List<string>? After { get; set; }
}

/// <summary>Fields shared by tasks and subtasks.</summary>
public abstract class WorkItem
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public decimal? Estimate { get; set; }
    public string? DoneWhen { get; set; }
    public List<string>? After { get; set; }
    public List<string>? SoftAfter { get; set; }
    public string? NeedsDecision { get; set; }
    public string? Status { get; set; }
}

public sealed class TaskItem : WorkItem
{
    public string? Lane { get; set; }
    public List<string>? Requirements { get; set; }
    public List<string>? Stories { get; set; }
    public List<Subtask>? Subtasks { get; set; }
}

public sealed class Subtask : WorkItem;
