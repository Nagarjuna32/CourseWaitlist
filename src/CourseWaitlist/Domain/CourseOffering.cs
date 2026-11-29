namespace CourseWaitlist.Domain;

/// <summary>
/// Aggregate root and single consistency boundary for one course offering. It owns the enrolled set and
/// the FIFO waitlist and guarantees, after every operation:
/// <list type="bullet">
/// <item>I1: enrolled count never exceeds capacity;</item>
/// <item>I2: a learner appears at most once across enrolled and waitlist;</item>
/// <item>I3: waitlist order is insertion (FIFO) order and is never reordered;</item>
/// <item>I4: a failed operation leaves the aggregate unchanged.</item>
/// </list>
/// The aggregate does not know why a learner is eligible; eligibility is injected as a predicate.
/// It is not thread-safe by itself: the application service serialises access.
/// </summary>
public sealed class CourseOffering
{
    private readonly List<LearnerId> _enrolled = [];
    private readonly List<LearnerId> _waitlist = [];

    public CourseOffering(CourseCode courseCode, int capacity)
    {
        ArgumentNullException.ThrowIfNull(courseCode);
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        CourseCode = courseCode;
        Capacity = capacity;
    }

    public CourseCode CourseCode { get; }

    public int Capacity { get; }

    /// <summary>Snapshot copy of enrolled learner ids, in enrolment order.</summary>
    public IReadOnlyList<LearnerId> Enrolled => _enrolled.ToArray();

    /// <summary>Snapshot copy of waitlisted learner ids, front of queue first.</summary>
    public IReadOnlyList<LearnerId> Waitlist => _waitlist.ToArray();

    public int SeatsAvailable => Capacity - _enrolled.Count;

    public bool IsEnrolled(LearnerId learnerId) => _enrolled.Contains(learnerId);

    public bool IsWaitlisted(LearnerId learnerId) => _waitlist.Contains(learnerId);

    /// <summary>1-based queue position, or <c>null</c> when the learner is not waitlisted.</summary>
    public int? WaitlistPosition(LearnerId learnerId)
    {
        var index = _waitlist.IndexOf(learnerId);
        return index < 0 ? null : index + 1;
    }

    /// <summary>Enrols the learner if a seat is free, otherwise appends them to the waitlist.</summary>
    public Placement Place(LearnerId learnerId)
    {
        ArgumentNullException.ThrowIfNull(learnerId);
        if (IsEnrolled(learnerId) || IsWaitlisted(learnerId))
        {
            throw new DuplicateParticipationException();
        }

        if (SeatsAvailable > 0)
        {
            _enrolled.Add(learnerId);
            return Placement.Enrolled;
        }

        _waitlist.Add(learnerId);
        return Placement.Waitlisted;
    }

    /// <summary>Releases the learner's seat. Does not promote; see <see cref="PromoteNext"/>.</summary>
    public void Drop(LearnerId learnerId)
    {
        ArgumentNullException.ThrowIfNull(learnerId);
        if (!_enrolled.Remove(learnerId))
        {
            throw new NotEnrolledException();
        }
    }

    /// <summary>Removes the learner from the waitlist.</summary>
    public void LeaveWaitlist(LearnerId learnerId)
    {
        ArgumentNullException.ThrowIfNull(learnerId);
        if (!_waitlist.Remove(learnerId))
        {
            throw new NotWaitlistedException();
        }
    }

    /// <summary>
    /// Promotes the earliest <em>eligible</em> waitlisted learner into a free seat. Ineligible learners are
    /// skipped but <b>retained</b> at their original position, so they keep their priority if they later
    /// become eligible. Returns the promoted learner, or <c>null</c> if nobody was promoted.
    /// </summary>
    public LearnerId? PromoteNext(Predicate<LearnerId> isEligible)
    {
        ArgumentNullException.ThrowIfNull(isEligible);
        if (SeatsAvailable < 1)
        {
            throw new OfferingFullException();
        }

        var index = _waitlist.FindIndex(isEligible);
        if (index < 0)
        {
            return null;
        }

        var promoted = _waitlist[index];
        _waitlist.RemoveAt(index);
        _enrolled.Add(promoted);
        return promoted;
    }
}
