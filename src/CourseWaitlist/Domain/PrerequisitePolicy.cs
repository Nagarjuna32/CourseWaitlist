using System.Collections.Frozen;

namespace CourseWaitlist.Domain;

/// <summary>A learner is eligible if and only if they completed every required course.</summary>
public sealed class PrerequisitePolicy : IEligibilityPolicy
{
    private readonly FrozenSet<CourseCode> _required;

    public PrerequisitePolicy(IEnumerable<CourseCode>? requiredCourses = null) =>
        _required = (requiredCourses ?? Array.Empty<CourseCode>()).ToFrozenSet();

    public IReadOnlySet<CourseCode> RequiredCourses => _required;

    public bool IsEligible(Learner learner)
    {
        ArgumentNullException.ThrowIfNull(learner);
        return learner.CompletedCourses.IsSupersetOf(_required);
    }
}
