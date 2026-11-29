using CourseWaitlist.Application;
using CourseWaitlist.Domain;
using CourseWaitlist.Infrastructure;
using Microsoft.Extensions.Logging;

namespace CourseWaitlist.Tests;

/// <summary>Builds a wired service and exposes small helpers (test-data builder pattern).</summary>
internal sealed class Harness
{
    internal const string Prerequisite = "CS101";

    internal Harness(
        int capacity = 2,
        IEnumerable<string>? prerequisites = null,
        IEligibilityPolicy? policy = null,
        ILearnerRepository? learners = null,
        ILogger<EnrollmentService>? logger = null)
    {
        Learners = learners ?? new InMemoryLearnerRepository();
        var required = (prerequisites ?? new[] { Prerequisite }).Select(code => CourseCode.Create(code));
        var offering = new CourseOffering(CourseCode.Create("CS201"), capacity);
        Service = new EnrollmentService(
            new InMemoryOfferingRepository(offering),
            Learners,
            policy ?? new PrerequisitePolicy(required),
            logger);
    }

    internal EnrollmentService Service { get; }

    internal ILearnerRepository Learners { get; }

    /// <summary>Registers (or replaces) a learner with the given completed courses.</summary>
    internal void Register(string id, params string[] courses) =>
        Learners.Save(new Learner(LearnerId.Create(id), courses.Select(code => CourseCode.Create(code))));

    /// <summary>Registers learners who satisfy the default prerequisite.</summary>
    internal void RegisterEligible(params string[] ids)
    {
        foreach (var id in ids)
        {
            Register(id, Prerequisite);
        }
    }

    internal void EnrollAll(params string[] ids)
    {
        foreach (var id in ids)
        {
            Service.Enroll(id);
        }
    }

    internal string State() => Describe(Service.Snapshot());

    internal static string Describe(OfferingSnapshot snapshot) =>
        $"E[{Join(snapshot.Enrolled)}] W[{Join(snapshot.Waitlist)}] free={snapshot.SeatsAvailable}";

    internal static string Join(IEnumerable<LearnerId> ids) => string.Join(",", ids.Select(id => id.Value));
}

/// <summary>Test double: a learner repository that can "lose" a record after the learner queued.</summary>
internal sealed class ForgetfulLearnerRepository : ILearnerRepository
{
    private readonly InMemoryLearnerRepository _inner = new();

    internal HashSet<string> Forgotten { get; } = [];

    public Learner? Find(LearnerId learnerId) =>
        Forgotten.Contains(learnerId.Value) ? null : _inner.Find(learnerId);

    public void Save(Learner learner) => _inner.Save(learner);
}

/// <summary>Test double: eligible for everyone, except it throws for one learner while armed.</summary>
internal sealed class ExplodingPolicy(string explodingId) : IEligibilityPolicy
{
    internal bool Armed { get; set; } = true;

    public bool IsEligible(Learner learner)
    {
        if (Armed && learner.Id.Value == explodingId)
        {
            throw new InvalidOperationException("Policy backend unavailable.");
        }

        return true;
    }
}

/// <summary>
/// Test double: always eligible but yields the thread inside the critical section, so a missing lock
/// cannot hide behind lucky scheduling. The policy is consulted between the "already enrolled?" check and
/// the seat assignment, which is exactly the window the service lock must close.
/// </summary>
internal sealed class YieldingPolicy : IEligibilityPolicy
{
    public bool IsEligible(Learner learner)
    {
        Thread.Sleep(1);
        return true;
    }
}

/// <summary>Test double: captures formatted log messages.</summary>
internal sealed class ListLogger<T> : ILogger<T>
{
    internal List<string> Messages { get; } = [];

    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Messages.Add(formatter(state, exception));
}
