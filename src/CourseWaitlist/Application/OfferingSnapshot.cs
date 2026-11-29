using CourseWaitlist.Domain;

namespace CourseWaitlist.Application;

/// <summary>Consistent, point-in-time, read-only view of the offering.</summary>
public sealed record OfferingSnapshot(
    CourseCode CourseCode,
    int Capacity,
    int SeatsAvailable,
    IReadOnlyList<LearnerId> Enrolled,
    IReadOnlyList<LearnerId> Waitlist);
