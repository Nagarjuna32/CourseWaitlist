namespace CourseWaitlist.Domain;

/// <summary>
/// Strategy: decides whether a learner may hold a seat or a waitlist place. The service depends only on
/// this abstraction, so a new rule is a new implementation, not a change to the service (Open/Closed).
/// </summary>
public interface IEligibilityPolicy
{
    bool IsEligible(Learner learner);
}
