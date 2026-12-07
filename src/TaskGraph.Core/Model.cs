namespace TaskGraph.Core;

// The file format taskgraph/1 as plain DTOs. Field names map to snake_case (see TaskGraphJson).
// Nothing here is computed and nothing has a date or a duration. Order comes only from what tasks
// provide and require: a task that requires a capability waits for the task that provides it.

public sealed class TaskGraphDocument
{
    public string? Format { get; set; }
    public ProjectInfo? Project { get; set; }
    public List<Requirement>? Requirements { get; set; }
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

    /// <summary>Capabilities every task of the story needs.</summary>
    public List<string>? Requires { get; set; }

    /// <summary>Capabilities every task of the story can start without, using a test double.</summary>
    public List<string>? SoftRequires { get; set; }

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

    /// <summary>Capabilities this task makes available to others. Each capability has exactly one provider.</summary>
    public List<string>? Provides { get; set; }

    /// <summary>Capabilities this task cannot start without.</summary>
    public List<string>? Requires { get; set; }

    /// <summary>Capabilities this task can start without, using a test double; the final check needs the real one.</summary>
    public List<string>? SoftRequires { get; set; }
    public string? NeedsDecision { get; set; }
    public string? Status { get; set; }
}
