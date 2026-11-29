using System.Collections.Concurrent;
using CourseWaitlist.Application;
using CourseWaitlist.Domain;

namespace CourseWaitlist.Infrastructure;

/// <summary>Thread-safe in-memory learner store.</summary>
public sealed class InMemoryLearnerRepository : ILearnerRepository
{
    private readonly ConcurrentDictionary<LearnerId, Learner> _learners = new();

    public Learner? Find(LearnerId learnerId) =>
        _learners.TryGetValue(learnerId, out var learner) ? learner : null;

    public void Save(Learner learner)
    {
        ArgumentNullException.ThrowIfNull(learner);
        _learners[learner.Id] = learner;
    }
}
