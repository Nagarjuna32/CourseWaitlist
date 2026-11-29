using CourseWaitlist.Application;
using CourseWaitlist.Domain;
using CourseWaitlist.Infrastructure;

namespace CourseWaitlist.Tests;

public class PrerequisitePolicyTests
{
    private static Learner Completed(params string[] courses) =>
        new(LearnerId.Create("a"), courses.Select(code => CourseCode.Create(code)));

    private static PrerequisitePolicy Requiring(params string[] courses) =>
        new(courses.Select(code => CourseCode.Create(code)));

    [Fact]
    public void Requires_every_listed_course()
    {
        var policy = Requiring("CS101", "MA101");

        Assert.True(policy.IsEligible(Completed("CS101", "MA101")));
        Assert.True(policy.IsEligible(Completed("CS101", "MA101", "X1")));
        Assert.False(policy.IsEligible(Completed("CS101")));
        Assert.False(policy.IsEligible(Completed()));
    }

    [Fact]
    public void No_prerequisites_means_everyone_is_eligible()
    {
        Assert.True(new PrerequisitePolicy().IsEligible(Completed()));
        Assert.True(new PrerequisitePolicy(null).IsEligible(Completed()));
    }

    [Fact]
    public void Exposes_required_courses_without_duplicates()
    {
        var policy = Requiring("CS101", "CS101");

        Assert.Single(policy.RequiredCourses);
    }

    [Fact]
    public void Rejects_a_null_learner()
    {
        Assert.Throws<ArgumentNullException>(() => Requiring().IsEligible(null!));
    }
}

public class OperationResultTests
{
    [Fact]
    public void Every_outcome_has_a_non_empty_message()
    {
        foreach (var outcome in Enum.GetValues<Outcome>())
        {
            Assert.False(string.IsNullOrWhiteSpace(OperationResult.Create(outcome, null).Message));
        }
    }

    [Fact]
    public void IsSuccess_is_true_only_for_state_changing_successes()
    {
        Outcome[] successes = [Outcome.Enrolled, Outcome.Waitlisted, Outcome.Dropped, Outcome.LeftWaitlist];

        foreach (var outcome in Enum.GetValues<Outcome>())
        {
            Assert.Equal(successes.Contains(outcome), OperationResult.Create(outcome, null).IsSuccess);
        }
    }

    [Fact]
    public void Carries_position_and_promotions()
    {
        var learner = LearnerId.Create("a");
        var promoted = new[] { LearnerId.Create("b") };

        var result = OperationResult.Create(Outcome.Waitlisted, learner, 2, promoted);

        Assert.Equal(2, result.WaitlistPosition);
        Assert.Same(promoted, result.Promoted);
        Assert.Equal(learner, result.LearnerId);
    }

    [Fact]
    public void Defaults_to_no_learner_position_or_promotions()
    {
        var result = OperationResult.Create(Outcome.InvalidRequest, null);

        Assert.Null(result.LearnerId);
        Assert.Null(result.WaitlistPosition);
        Assert.Empty(result.Promoted);
    }
}

public class RepositoryTests
{
    private static Learner Make(string id, params string[] courses) =>
        new(LearnerId.Create(id), courses.Select(code => CourseCode.Create(code)));

    [Fact]
    public void Learner_repository_finds_saves_and_replaces()
    {
        var repository = new InMemoryLearnerRepository();
        Assert.Null(repository.Find(LearnerId.Create("a")));

        repository.Save(Make("a"));
        Assert.Empty(repository.Find(LearnerId.Create("a"))!.CompletedCourses);

        repository.Save(Make("a", "CS101"));
        Assert.Single(repository.Find(LearnerId.Create("a"))!.CompletedCourses);
    }

    [Fact]
    public void Learner_repository_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => new InMemoryLearnerRepository().Save(null!));
    }

    [Fact]
    public void Offering_repository_gets_and_saves()
    {
        var first = new CourseOffering(CourseCode.Create("CS201"), 1);
        var second = new CourseOffering(CourseCode.Create("CS202"), 2);
        var repository = new InMemoryOfferingRepository(first);

        Assert.Same(first, repository.GetOffering());
        repository.Save(second);
        Assert.Same(second, repository.GetOffering());
    }

    [Fact]
    public void Offering_repository_rejects_null()
    {
        var offering = new CourseOffering(CourseCode.Create("CS201"), 1);

        Assert.Throws<ArgumentNullException>(() => new InMemoryOfferingRepository(null!));
        Assert.Throws<ArgumentNullException>(() => new InMemoryOfferingRepository(offering).Save(null!));
    }
}
