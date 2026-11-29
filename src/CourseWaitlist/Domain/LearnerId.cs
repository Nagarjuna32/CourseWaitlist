using System.Diagnostics.CodeAnalysis;

namespace CourseWaitlist.Domain;

/// <summary>Value object: a validated learner identifier. Invalid values cannot be constructed.</summary>
public sealed record LearnerId
{
    private LearnerId(string value) => Value = value;

    public string Value { get; }

    public static bool TryCreate(string? value, [NotNullWhen(true)] out LearnerId? learnerId)
    {
        if (IdentifierRules.IsValid(value))
        {
            learnerId = new LearnerId(value);
            return true;
        }

        learnerId = null;
        return false;
    }

    public static LearnerId Create(string? value) =>
        TryCreate(value, out var learnerId)
            ? learnerId
            : throw new ArgumentException("Value is not a valid learner identifier.", nameof(value));

    public override string ToString() => Value;
}
