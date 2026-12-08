namespace TaskGraph.Core;

// The file format taskgraph/1 as plain DTOs. Field names map to snake_case (see TaskGraphJson).
// Nothing here is computed and nothing has a date or a duration. Order comes only from what tasks
// provide and require: a task that requires a capability waits for the task that provides it.

public sealed class TaskGraphDocument
{
    public string? Format { get; set; }
    public ProjectInfo? Project { get; set; }
    public List<Requirement>? Requirements { get; set; }

    /// <summary>Optional list of capabilities with a one-sentence description; when present, every name must be in it.</summary>
    public List<Capability>? Capabilities { get; set; }

    /// <summary>Questions the requirements do not answer; people decide them.</summary>
    public List<Decision>? Decisions { get; set; }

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

public sealed class Capability
{
    public string? Id { get; set; }
    public string? Description { get; set; }
}

/// <summary>An open question with options and an owner. Without <see cref="Choice"/> the decision is still open.</summary>
public sealed class Decision
{
    public string? Id { get; set; }
    public string? Question { get; set; }
    public List<string>? Options { get; set; }
    public string? Owner { get; set; }

    [System.Text.Json.Serialization.JsonPropertyName("decision")]
    public string? Choice { get; set; }
    public string? Description { get; set; }

    public bool IsOpen => string.IsNullOrWhiteSpace(Choice);
}

/// <summary>An acceptance criterion of a story; tasks say which ones they cover.</summary>
public sealed class AcceptanceCriterion
{
    public string? Id { get; set; }
    public string? Text { get; set; }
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
    public List<AcceptanceCriterion>? Acceptance { get; set; }

    /// <summary>Capabilities every task of the story needs.</summary>
    public List<string>? Requires { get; set; }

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

    /// <summary>Acceptance criteria this task closes: "AC-1" of its own story or "US-08/AC-7" of another one.</summary>
    public List<string>? Covers { get; set; }

    /// <summary>Requirements that concern this task in particular, on top of its story's ones.</summary>
    public List<string>? Requirements { get; set; }

    /// <summary>Decisions the task cannot be finished without.</summary>
    public List<string>? Decisions { get; set; }
}
