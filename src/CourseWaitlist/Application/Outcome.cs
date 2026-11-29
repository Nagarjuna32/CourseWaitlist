namespace CourseWaitlist.Application;

/// <summary>Every distinct result an enrol or drop request can have.</summary>
public enum Outcome
{
    Enrolled,
    Waitlisted,
    AlreadyEnrolled,
    AlreadyWaitlisted,
    Ineligible,
    UnknownLearner,
    InvalidRequest,
    Dropped,
    LeftWaitlist,
    NotEnrolled,
}
