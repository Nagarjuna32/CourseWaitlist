using CourseWaitlist.Domain;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CourseWaitlist.Application;

/// <summary>
/// Application service (Service Layer): validates untrusted input, runs each command as one atomic unit
/// under a lock, applies the eligibility policy and maps outcomes to <see cref="OperationResult"/>.
/// All seat and queue rules live in <see cref="CourseOffering"/>.
/// <para>
/// Policy: eligibility is evaluated when a learner asks for a place <b>and again</b> when a seat becomes
/// available, against the learner's current record. An ineligible learner at the front of the queue is
/// <b>skipped and retained</b> in position and is never enrolled while ineligible. A seat is never left
/// vacant while an eligible learner waits: every command that can free or find a seat first reconciles
/// the waitlist.
/// </para>
/// </summary>
public sealed partial class EnrollmentService
{
    private const string EnrollOperation = "enroll";
    private const string DropOperation = "drop";

    // One lock = one transaction boundary for this single-process slice.
    private readonly Lock _gate = new();
    private readonly IOfferingRepository _offerings;
    private readonly ILearnerRepository _learners;
    private readonly IEligibilityPolicy _policy;
    private readonly ILogger<EnrollmentService> _logger;

    public EnrollmentService(
        IOfferingRepository offerings,
        ILearnerRepository learners,
        IEligibilityPolicy policy,
        ILogger<EnrollmentService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(offerings);
        ArgumentNullException.ThrowIfNull(learners);
        ArgumentNullException.ThrowIfNull(policy);
        _offerings = offerings;
        _learners = learners;
        _policy = policy;
        _logger = logger ?? NullLogger<EnrollmentService>.Instance;
    }

    /// <summary>Enrols the learner, waitlists them when full, or explains why not.</summary>
    public OperationResult Enroll(string? learnerId)
    {
        if (!LearnerId.TryCreate(learnerId, out var id))
        {
            return Record(EnrollOperation, OperationResult.Create(Outcome.InvalidRequest, null));
        }

        OperationResult result;
        lock (_gate)
        {
            var offering = _offerings.GetOffering();
            result = EnrollLocked(offering, id);
            _offerings.Save(offering);
        }

        return Record(EnrollOperation, result);
    }

    /// <summary>Drops the learner, promotes the next eligible one, or explains why not.</summary>
    public OperationResult Drop(string? learnerId)
    {
        if (!LearnerId.TryCreate(learnerId, out var id))
        {
            return Record(DropOperation, OperationResult.Create(Outcome.InvalidRequest, null));
        }

        OperationResult result;
        lock (_gate)
        {
            var offering = _offerings.GetOffering();
            result = DropLocked(offering, id);
            _offerings.Save(offering);
        }

        return Record(DropOperation, result);
    }

    /// <summary>Returns a consistent read-only view of seats and waitlist.</summary>
    public OfferingSnapshot Snapshot()
    {
        lock (_gate)
        {
            var offering = _offerings.GetOffering();
            return new OfferingSnapshot(
                offering.CourseCode,
                offering.Capacity,
                offering.SeatsAvailable,
                offering.Enrolled,
                offering.Waitlist);
        }
    }

    // Only constant strings and enum values are logged - never caller input.
    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "operation={Operation} outcome={Outcome}")]
    private static partial void LogOutcome(ILogger logger, string operation, Outcome outcome);

    // ---- command bodies (always called with the lock held) ----------------

    private OperationResult EnrollLocked(CourseOffering offering, LearnerId learnerId)
    {
        if (offering.IsEnrolled(learnerId))
        {
            return OperationResult.Create(Outcome.AlreadyEnrolled, learnerId);
        }

        if (offering.IsWaitlisted(learnerId))
        {
            return OperationResult.Create(
                Outcome.AlreadyWaitlisted,
                learnerId,
                offering.WaitlistPosition(learnerId));
        }

        var learner = _learners.Find(learnerId);
        if (learner is null)
        {
            return OperationResult.Create(Outcome.UnknownLearner, learnerId);
        }

        if (!_policy.IsEligible(learner))
        {
            return OperationResult.Create(Outcome.Ineligible, learnerId);
        }

        // Preserve FIFO fairness: earlier eligible waiters get any free seat first.
        var promoted = FillVacantSeats(offering);
        return offering.Place(learnerId) == Placement.Enrolled
            ? OperationResult.Create(Outcome.Enrolled, learnerId, promoted: promoted)
            : OperationResult.Create(
                Outcome.Waitlisted,
                learnerId,
                offering.WaitlistPosition(learnerId),
                promoted);
    }

    private OperationResult DropLocked(CourseOffering offering, LearnerId learnerId)
    {
        if (offering.IsEnrolled(learnerId))
        {
            offering.Drop(learnerId);
            var promoted = FillVacantSeats(offering);
            return OperationResult.Create(Outcome.Dropped, learnerId, promoted: promoted);
        }

        if (offering.IsWaitlisted(learnerId))
        {
            offering.LeaveWaitlist(learnerId);
            return OperationResult.Create(Outcome.LeftWaitlist, learnerId);
        }

        return OperationResult.Create(Outcome.NotEnrolled, learnerId);
    }

    // ---- helpers -----------------------------------------------------------

    /// <summary>Promotes the earliest eligible waiters while seats remain; returns who moved.</summary>
    private List<LearnerId> FillVacantSeats(CourseOffering offering)
    {
        List<LearnerId> promoted = [];
        while (offering.SeatsAvailable > 0)
        {
            var next = offering.PromoteNext(IsEligible);
            if (next is null)
            {
                break;
            }

            promoted.Add(next);
        }

        return promoted;
    }

    private bool IsEligible(LearnerId learnerId)
    {
        var learner = _learners.Find(learnerId);
        return learner is not null && _policy.IsEligible(learner);
    }

    private OperationResult Record(string operation, OperationResult result)
    {
        LogOutcome(_logger, operation, result.Outcome);
        return result;
    }
}
