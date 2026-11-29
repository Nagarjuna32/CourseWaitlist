using System.Diagnostics.CodeAnalysis;

namespace CourseWaitlist.Domain;

/// <summary>Value object: a validated course code. Invalid values cannot be constructed.</summary>
public sealed record CourseCode
{
    private CourseCode(string value) => Value = value;

    public string Value { get; }

    public static bool TryCreate(string? value, [NotNullWhen(true)] out CourseCode? courseCode)
    {
        if (IdentifierRules.IsValid(value))
        {
            courseCode = new CourseCode(value);
            return true;
        }

        courseCode = null;
        return false;
    }

    public static CourseCode Create(string? value) =>
        TryCreate(value, out var courseCode)
            ? courseCode
            : throw new ArgumentException("Value is not a valid course code.", nameof(value));

    public override string ToString() => Value;
}
