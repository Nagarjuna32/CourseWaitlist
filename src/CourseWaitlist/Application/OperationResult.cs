using System.Collections.Frozen;
using CourseWaitlist.Domain;

namespace CourseWaitlist.Application;

/// <summary>
/// Result object returned by the service. Expected business conditions (duplicate request, ineligible
/// learner, repeated drop, ...) are values, not exceptions, so callers handle them uniformly and state is
/// never left half-modified by exception control flow. Messages are constants and never echo caller input,
/// which prevents log forging and reflected content in any adapter that prints them.
/// </summary>
public sealed record OperationResult(
    Outcome Outcome,
    LearnerId? LearnerId,
    string Message,
    int? WaitlistPosition,
    IReadOnlyList<LearnerId> Promoted)
{
    private static readonly FrozenDictionary<Outcome, string> Messages = new Dictionary<Outcome, string>
    {
        [Outcome.Enrolled] = "Learner enrolled.",
        [Outcome.Waitlisted] = "Course is full; learner added to the waitlist.",
        [Outcome.AlreadyEnrolled] = "Learner is already enrolled; no change made.",
        [Outcome.AlreadyWaitlisted] = "Learner is already on the waitlist; no change made.",
        [Outcome.Ineligible] = "Learner does not meet the prerequisites; no change made.",
        [Outcome.UnknownLearner] = "Learner is not registered; no change made.",
        [Outcome.InvalidRequest] = "Request is invalid; no change made.",
        [Outcome.Dropped] = "Learner dropped; seat released.",
        [Outcome.LeftWaitlist] = "Learner removed from the waitlist.",
        [Outcome.NotEnrolled] = "Learner is neither enrolled nor waitlisted; no change made.",
    }.ToFrozenDictionary();

    /// <summary>True when the request changed state as intended.</summary>
    public bool IsSuccess =>
        Outcome is Outcome.Enrolled or Outcome.Waitlisted or Outcome.Dropped or Outcome.LeftWaitlist;

    /// <summary>Builds a result with the canonical message for <paramref name="outcome"/>.</summary>
    public static OperationResult Create(
        Outcome outcome,
        LearnerId? learnerId,
        int? waitlistPosition = null,
        IReadOnlyList<LearnerId>? promoted = null) =>
        new(outcome, learnerId, Messages[outcome], waitlistPosition, promoted ?? Array.Empty<LearnerId>());
}
