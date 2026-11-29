namespace CourseWaitlist.Domain;

/// <summary>
/// Base type for aggregate invariant violations. The application service turns every expected business
/// condition into an <c>OperationResult</c>; these exceptions are defence in depth so the aggregate can
/// never be driven into an inconsistent state, even by a faulty caller.
/// </summary>
public abstract class DomainException : Exception
{
    protected DomainException(string message)
        : base(message)
    {
    }
}

/// <summary>The learner is already enrolled or already on the waitlist.</summary>
public sealed class DuplicateParticipationException : DomainException
{
    public DuplicateParticipationException()
        : base("Learner is already enrolled or waitlisted.")
    {
    }
}

/// <summary>A seat was needed but none is available.</summary>
public sealed class OfferingFullException : DomainException
{
    public OfferingFullException()
        : base("No free seat is available.")
    {
    }
}

/// <summary>The learner holds no seat in the offering.</summary>
public sealed class NotEnrolledException : DomainException
{
    public NotEnrolledException()
        : base("Learner holds no seat.")
    {
    }
}

/// <summary>The learner is not on the waitlist.</summary>
public sealed class NotWaitlistedException : DomainException
{
    public NotWaitlistedException()
        : base("Learner is not on the waitlist.")
    {
    }
}
