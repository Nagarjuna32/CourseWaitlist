using System.Diagnostics.CodeAnalysis;

namespace CourseWaitlist.Domain;

/// <summary>
/// Single definition of what a safe identifier looks like: 1-64 ASCII letters, digits, '_' or '-'.
/// Hand-written (no regular expression) so there is no ReDoS surface, and the closed alphabet keeps
/// untrusted input away from logs, terminals and downstream queries.
/// </summary>
internal static class IdentifierRules
{
    internal const int MaxLength = 64;

    internal static bool IsValid([NotNullWhen(true)] string? value) =>
        value is { Length: >= 1 and <= MaxLength } && value.All(IsAllowed);

    private static bool IsAllowed(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '_' or '-';
}
