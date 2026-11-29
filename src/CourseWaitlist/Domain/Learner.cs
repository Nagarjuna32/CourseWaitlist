using System.Collections.Frozen;

namespace CourseWaitlist.Domain;

/// <summary>Immutable learner record: an identifier and the course codes the learner has completed.</summary>
public sealed class Learner
{
    public Learner(LearnerId id, IEnumerable<CourseCode>? completedCourses = null)
    {
        ArgumentNullException.ThrowIfNull(id);
        Id = id;
        CompletedCourses = (completedCourses ?? Array.Empty<CourseCode>()).ToFrozenSet();
    }

    public LearnerId Id { get; }

    public IReadOnlySet<CourseCode> CompletedCourses { get; }
}
