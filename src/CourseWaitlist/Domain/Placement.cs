namespace CourseWaitlist.Domain;

/// <summary>Where a learner ended up after a successful <see cref="CourseOffering.Place"/> call.</summary>
public enum Placement
{
    Enrolled,
    Waitlisted,
}
