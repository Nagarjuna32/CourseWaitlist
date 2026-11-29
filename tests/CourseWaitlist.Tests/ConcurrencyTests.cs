using CourseWaitlist.Application;
using CourseWaitlist.Domain;
using CourseWaitlist.Infrastructure;

namespace CourseWaitlist.Tests;

/// <summary>The service lock must keep every invariant under contention.</summary>
public class ConcurrencyTests
{
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(30);

    /// <summary>Wires a service whose policy yields inside the critical section to widen race windows.</summary>
    private static (EnrollmentService Service, InMemoryLearnerRepository Learners) Build(int capacity)
    {
        var learners = new InMemoryLearnerRepository();
        var service = new EnrollmentService(
            new InMemoryOfferingRepository(new CourseOffering(CourseCode.Create("CS201"), capacity)),
            learners,
            new YieldingPolicy());
        return (service, learners);
    }

    private static void Register(InMemoryLearnerRepository learners, IEnumerable<string> ids)
    {
        foreach (var id in ids)
        {
            learners.Save(new Learner(LearnerId.Create(id)));
        }
    }

    /// <summary>Runs every action on its own dedicated thread, released together by a barrier.</summary>
    private static List<OperationResult> RunConcurrently(IReadOnlyList<Func<OperationResult>> actions)
    {
        using var barrier = new Barrier(actions.Count);
        var tasks = actions
            .Select(action => Task.Factory.StartNew(
                () =>
                {
                    barrier.SignalAndWait(WaitLimit);
                    return action();
                },
                TaskCreationOptions.LongRunning))
            .ToArray();

        Assert.True(Task.WaitAll(tasks, WaitLimit), "Concurrent operations did not finish in time.");
        return tasks.Select(task => task.Result).ToList();
    }

    [Fact]
    public void Distinct_learners_never_exceed_capacity_or_duplicate()
    {
        const int capacity = 5;
        const int total = 60;
        var (service, learners) = Build(capacity);
        var ids = Enumerable.Range(0, total).Select(i => $"l{i}").ToList();
        Register(learners, ids);

        var results = RunConcurrently(ids.Select(id => (Func<OperationResult>)(() => service.Enroll(id))).ToList());

        Assert.Equal(capacity, results.Count(r => r.Outcome == Outcome.Enrolled));
        Assert.Equal(total - capacity, results.Count(r => r.Outcome == Outcome.Waitlisted));
        var snapshot = service.Snapshot();
        Assert.Equal(capacity, snapshot.Enrolled.Count);
        Assert.Equal(total - capacity, snapshot.Waitlist.Count);
        Assert.Equal(total, snapshot.Enrolled.Concat(snapshot.Waitlist).Distinct().Count());
        var positions = results
            .Where(r => r.Outcome == Outcome.Waitlisted)
            .Select(r => r.WaitlistPosition!.Value)
            .Order();
        Assert.Equal(Enumerable.Range(1, total - capacity), positions);
    }

    [Fact]
    public void Same_learner_requested_concurrently_is_enrolled_exactly_once()
    {
        var (service, learners) = Build(capacity: 3);
        Register(learners, ["a"]);

        var results = RunConcurrently(
            Enumerable.Range(0, 32).Select(_ => (Func<OperationResult>)(() => service.Enroll("a"))).ToList());

        Assert.Equal(1, results.Count(r => r.Outcome == Outcome.Enrolled));
        Assert.Equal(31, results.Count(r => r.Outcome == Outcome.AlreadyEnrolled));
        Assert.Equal("a", Harness.Join(service.Snapshot().Enrolled));
    }

    [Fact]
    public void Same_seat_dropped_concurrently_promotes_exactly_one_learner()
    {
        var (service, learners) = Build(capacity: 1);
        Register(learners, ["a", "b", "c"]);
        foreach (var id in new[] { "a", "b", "c" })
        {
            service.Enroll(id);
        }

        var results = RunConcurrently(
            Enumerable.Range(0, 16).Select(_ => (Func<OperationResult>)(() => service.Drop("a"))).ToList());

        Assert.Equal(1, results.Count(r => r.Outcome == Outcome.Dropped));
        Assert.Equal(15, results.Count(r => r.Outcome == Outcome.NotEnrolled));
        Assert.Equal("E[b] W[c] free=0", Harness.Describe(service.Snapshot()));
    }

    [Fact]
    public void Mixed_drops_and_enrolments_preserve_invariants()
    {
        const int capacity = 4;
        var (service, learners) = Build(capacity);
        var initial = Enumerable.Range(0, 10).Select(i => $"i{i}").ToList();
        var late = Enumerable.Range(0, 20).Select(i => $"n{i}").ToList();
        Register(learners, initial.Concat(late));
        foreach (var id in initial)
        {
            service.Enroll(id);
        }

        var actions = initial.Take(4).Select(id => (Func<OperationResult>)(() => service.Drop(id)))
            .Concat(late.Select(id => (Func<OperationResult>)(() => service.Enroll(id))))
            .ToList();
        RunConcurrently(actions);

        var snapshot = service.Snapshot();
        var everyone = snapshot.Enrolled.Concat(snapshot.Waitlist).ToList();
        Assert.True(snapshot.Enrolled.Count <= capacity);
        Assert.Equal(everyone.Count, everyone.Distinct().Count()); // no duplicates
        Assert.Equal(capacity - snapshot.Enrolled.Count, snapshot.SeatsAvailable);
        Assert.True(snapshot.SeatsAvailable == 0 || snapshot.Waitlist.Count == 0); // no vacant seat with waiters
        Assert.Equal(initial.Count - 4 + late.Count, everyone.Count);
    }
}
