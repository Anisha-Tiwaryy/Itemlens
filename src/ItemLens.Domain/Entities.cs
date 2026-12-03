namespace ItemLens.Domain;

public enum ItemStatus
{
    Active = 0,
    UnderReview = 1,
    Retired = 2,
}

/// <summary>A timed assessment (for example a numerical reasoning test) made of multiple-choice items.</summary>
public class Assessment
{
    public Guid Id { get; set; }
    public string Code { get; set; } = "";
    public string Title { get; set; } = "";
    public int TimeLimitMinutes { get; set; }
    public List<Item> Items { get; set; } = new();
}

/// <summary>One multiple-choice question. Options are fixed at four (A to D).</summary>
public class Item
{
    public int Id { get; set; }
    public Guid AssessmentId { get; set; }
    public int Position { get; set; }
    public string Stem { get; set; } = "";
    public string OptionA { get; set; } = "";
    public string OptionB { get; set; } = "";
    public string OptionC { get; set; } = "";
    public string OptionD { get; set; } = "";
    public char Key { get; set; }
    public ItemStatus Status { get; set; } = ItemStatus.Active;
    public string? ReviewNote { get; set; }

    public static readonly char[] OptionLabels = { 'A', 'B', 'C', 'D' };

    public string OptionText(char label) => label switch
    {
        'A' => OptionA,
        'B' => OptionB,
        'C' => OptionC,
        'D' => OptionD,
        _ => throw new ArgumentOutOfRangeException(nameof(label), label, "Option must be A, B, C or D."),
    };

    public static bool IsValidOption(char label) => label is 'A' or 'B' or 'C' or 'D';
}

/// <summary>One candidate's sitting of an assessment.</summary>
public class Attempt
{
    public Guid Id { get; set; }
    public Guid AssessmentId { get; set; }
    public string CandidateRef { get; set; } = "";
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset Deadline { get; set; }
    public DateTimeOffset? SubmittedAt { get; set; }
    public List<AttemptResponse> Responses { get; set; } = new();

    // Filled in on submit.
    public int? RawScore { get; set; }
    public int? ScoredItemCount { get; set; }
    public double? Percentile { get; set; }
    public double? ResponseTimeEffort { get; set; }
    public string? IntegrityFlags { get; set; }

    public bool IsSubmitted => SubmittedAt.HasValue;
}

public class AttemptResponse
{
    public int Id { get; set; }
    public Guid AttemptId { get; set; }
    public int ItemId { get; set; }
    public char SelectedOption { get; set; }
    public int ElapsedMs { get; set; }
    public DateTimeOffset AnsweredAt { get; set; }
}
