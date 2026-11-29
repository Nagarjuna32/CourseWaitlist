using CourseWaitlist.Domain;

namespace CourseWaitlist.Application;

/// <summary>Port for learner look-up and storage (Repository pattern).</summary>
public interface ILearnerRepository
{
    /// <summary>Returns the learner, or <c>null</c> when unknown.</summary>
    Learner? Find(LearnerId learnerId);

    /// <summary>Inserts or replaces the learner record.</summary>
    void Save(Learner learner);
}
