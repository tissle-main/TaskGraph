namespace TaskGraph.Core;

// The file format taskgraph/1 as plain DTOs. Field names map to snake_case (see TaskGraphJson).
// Nothing here is computed and nothing has a date or a duration. Order comes only from what work items
// provide and require: an item that requires a capability waits for the item that provides it.
// A work item is a User Story (by default the whole story is one piece of work) or a separate task.

public sealed class TaskGraphDocument
{
    public string? Format { get; set; }
    public ProjectInfo? Project { get; set; }
    public List<Requirement>? Requirements { get; set; }

    /// <summary>Optional list of capabilities with a one-sentence description; when present, every name must be in it.</summary>
    public List<Capability>? Capabilities { get; set; }

    /// <summary>Questions the requirements do not answer; people decide them.</summary>
    public List<Decision>? Decisions { get; set; }

    /// <summary>Definition of Done shared by every story: a story is done when its criteria and these hold.</summary>
    public List<string>? DefinitionOfDone { get; set; }

    public List<Story>? Stories { get; set; }

    public const string CurrentFormat = "taskgraph/1";
}

public sealed class ProjectInfo
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// A requirement. Kind says what it is about and which fields describe it (spec: "Вимоги"):
/// a business goal is measured by a result, a functional requirement by a test, a non-functional one by a number.
/// </summary>
public sealed class Requirement
{
    public const string Business = "business", User = "user", Functional = "functional", NonFunctional = "nonfunctional",
        Constraint = "constraint", BusinessRule = "business_rule", Interface = "interface", Transition = "transition";

    // Common to every kind.
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Kind { get; set; }
    public string? Text { get; set; }
    public string? Source { get; set; }
    public string? Rationale { get; set; }
    public string? Priority { get; set; }
    public string? Owner { get; set; }
    public List<string>? Related { get; set; }

    // Business: what changes for the business and how it is measured.
    public string? Goal { get; set; }
    public string? Metric { get; set; }
    public string? ScopeOut { get; set; }

    // Business and non-functional: the value to reach.
    public string? Target { get; set; }

    // User: who can do what, under which conditions.
    public string? Who { get; set; }
    public string? Can { get; set; }
    public string? Conditions { get; set; }

    // Functional: EARS pattern and how it is verified.
    public string? Ears { get; set; }
    public string? Verification { get; set; }
    public string? FitCriterion { get; set; }

    // Non-functional: quality attribute, what and how it is measured.
    public string? Quality { get; set; }
    public string? Measure { get; set; }
    public string? Method { get; set; }
    public string? Minimum { get; set; }
    public string? AppliesTo { get; set; }

    // Constraint and business rule.
    public string? Category { get; set; }
    public string? Consequences { get; set; }
    public string? Formula { get; set; }

    // Interface or data.
    public string? Parties { get; set; }
    public string? Channel { get; set; }
    public string? Format { get; set; }
    public List<string>? Fields { get; set; }
    public string? Frequency { get; set; }
    public string? OnError { get; set; }

    // Transition.
    public string? DoneCondition { get; set; }
    public string? When { get; set; }
    public string? After { get; set; }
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

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsOpen => string.IsNullOrWhiteSpace(Choice);
}

/// <summary>An acceptance criterion of a story; tasks say which ones they cover.</summary>
public sealed class AcceptanceCriterion
{
    public string? Id { get; set; }
    public string? Text { get; set; }
}

/// <summary>What a User Story and a separate task have in common: both are work that gets a step.</summary>
public abstract class WorkItem
{
    public string? Id { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }

    /// <summary>Capabilities this item makes available to others. Each capability has exactly one provider.</summary>
    public List<string>? Provides { get; set; }

    /// <summary>Capabilities this item cannot start without.</summary>
    public List<string>? Requires { get; set; }

    /// <summary>Capabilities this item can start without, using a test double; the final check needs the real one.</summary>
    public List<string>? SoftRequires { get; set; }

    /// <summary>
    /// Acceptance criteria this item closes. A story closes its own criteria by itself, so here it lists only
    /// criteria of other stories ("US-08/AC-7"); a task may also list "AC-1" of its own story.
    /// </summary>
    public List<string>? Covers { get; set; }

    /// <summary>Requirements this item implements (a task: on top of its story's ones).</summary>
    public List<string>? Requirements { get; set; }

    /// <summary>Decisions the item cannot be finished without.</summary>
    public List<string>? Decisions { get; set; }
}

/// <summary>
/// A User Story (kind "story", the default) or a group of technical work (kind "technical").
/// A User Story is itself one piece of work: its steps are the plan, its criteria say when it is done.
/// A technical group only holds tasks.
/// </summary>
public sealed class Story : WorkItem
{
    public const string KindStory = "story";
    public const string KindTechnical = "technical";

    public string? Kind { get; set; }
    public string? Owner { get; set; }
    public string? As { get; set; }
    public string? Want { get; set; }
    public string? SoThat { get; set; }
    public List<AcceptanceCriterion>? Acceptance { get; set; }

    /// <summary>Implementation plan of the story: what to do, written by whoever does it. Not a list of criteria.</summary>
    public List<string>? Steps { get; set; }

    /// <summary>Separate tasks: parts other stories need earlier, parts done by other people, or technical work.</summary>
    public List<WorkTask>? Tasks { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsTechnical => Kind == KindTechnical;
}

/// <summary>A separate task. It has no criteria of its own, so it says when it is done.</summary>
public sealed class WorkTask : WorkItem
{
    public string? DoneWhen { get; set; }
}
