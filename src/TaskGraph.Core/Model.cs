namespace TaskGraph.Core;

// The file format taskgraph/1 as plain DTOs. Field names map to snake_case (see TaskGraphJson).
// Nothing here is computed and nothing has a date or a duration: order comes from dependencies only.

public sealed class TaskGraphDocument
{
    public string? Format { get; set; }
    public ProjectInfo? Project { get; set; }
    public List<Requirement>? Requirements { get; set; }
    public List<Milestone>? Milestones { get; set; }
    public List<Story>? Stories { get; set; }

    public const string CurrentFormat = "taskgraph/1";
}

public sealed class ProjectInfo
{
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

/// <summary>A User Story (kind "story", the default) or a group of technical work (kind "technical").</summary>
public sealed class Story
{
    public const string KindStory = "story";
    public const string KindTechnical = "technical";

    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Kind { get; set; }
    public string? As { get; set; }
    public string? Want { get; set; }
    public string? SoThat { get; set; }
    public string? Description { get; set; }
    public List<string>? Requirements { get; set; }
    public List<string>? After { get; set; }
    public List<string>? SoftAfter { get; set; }
    public List<WorkTask>? Tasks { get; set; }

    public bool IsTechnical => Kind == KindTechnical;
}

/// <summary>A task inside a story: the unit of work that gets a step.</summary>
public sealed class WorkTask
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? DoneWhen { get; set; }
    public List<string>? After { get; set; }
    public List<string>? SoftAfter { get; set; }
    public string? NeedsDecision { get; set; }
    public string? Status { get; set; }
}
