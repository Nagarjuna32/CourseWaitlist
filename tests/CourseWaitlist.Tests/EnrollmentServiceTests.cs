using CourseWaitlist.Application;
using CourseWaitlist.Domain;
using CourseWaitlist.Infrastructure;

namespace CourseWaitlist.Tests;

/// <summary>Acceptance-level tests for <see cref="EnrollmentService"/> (maps to criteria AC1-AC5).</summary>
public class EnrollmentServiceTests
{
    // ---- AC1: enrol when capacity remains and the prerequisite is met -----------------------------

    [Fact]
    public void Enrols_eligible_learners_while_capacity_remains()
    {
        var h = new Harness(capacity: 2);
        h.RegisterEligible("a", "b");

        var first = h.Service.Enroll("a");
        var second = h.Service.Enroll("b");

        Assert.Equal(Outcome.Enrolled, first.Outcome);
        Assert.Equal(Outcome.Enrolled, second.Outcome);
        Assert.True(first.IsSuccess && second.IsSuccess);
        Assert.Equal("E[a,b] W[] free=0", h.State());
        var snapshot = h.Service.Snapshot();
        Assert.Equal(("CS201", 2), (snapshot.CourseCode.Value, snapshot.Capacity));
    }

    [Fact]
    public void Offering_without_prerequisites_admits_any_registered_learner()
    {
        var h = new Harness(capacity: 1, prerequisites: []);
        h.Register("a");

        Assert.Equal(Outcome.Enrolled, h.Service.Enroll("a").Outcome);
    }

    [Fact]
    public void Unregistered_learner_is_rejected_without_state_change()
    {
        var h = new Harness();

        var result = h.Service.Enroll("ghost");

        Assert.Equal(Outcome.UnknownLearner, result.Outcome);
        Assert.False(result.IsSuccess);
        Assert.Equal("E[] W[] free=2", h.State());
    }

    // ---- AC2: waitlist once when full; duplicates create no records -------------------------------

    [Fact]
    public void Eligible_learner_joins_the_waitlist_when_full_with_positions()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c");
        h.Service.Enroll("a");

        var second = h.Service.Enroll("b");
        var third = h.Service.Enroll("c");

        Assert.Equal((Outcome.Waitlisted, 1), (second.Outcome, second.WaitlistPosition!.Value));
        Assert.Equal((Outcome.Waitlisted, 2), (third.Outcome, third.WaitlistPosition!.Value));
        Assert.Equal("E[a] W[b,c] free=0", h.State());
    }

    [Fact]
    public void Duplicate_enrol_of_an_enrolled_learner_creates_no_record()
    {
        var h = new Harness(capacity: 2);
        h.RegisterEligible("a");
        h.Service.Enroll("a");

        var repeat = h.Service.Enroll("a");

        Assert.Equal(Outcome.AlreadyEnrolled, repeat.Outcome);
        Assert.False(repeat.IsSuccess);
        Assert.Equal("E[a] W[] free=1", h.State());
    }

    [Fact]
    public void Duplicate_enrol_of_a_waitlisted_learner_creates_no_record()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c");
        h.EnrollAll("a", "b", "c");

        var repeat = h.Service.Enroll("c");

        Assert.Equal((Outcome.AlreadyWaitlisted, 2), (repeat.Outcome, repeat.WaitlistPosition!.Value));
        Assert.Equal("E[a] W[b,c] free=0", h.State());
    }

    // ---- AC3: drop opens a seat and promotes the earliest eligible learner (FIFO) -----------------

    [Fact]
    public void Drop_promotes_the_earliest_waitlisted_learner_each_time()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c", "d");
        h.EnrollAll("a", "b", "c", "d");

        var first = h.Service.Drop("a");
        Assert.Equal(Outcome.Dropped, first.Outcome);
        Assert.Equal("b", Harness.Join(first.Promoted));
        Assert.Equal("E[b] W[c,d] free=0", h.State());

        Assert.Equal("c", Harness.Join(h.Service.Drop("b").Promoted));
        Assert.Equal("E[c] W[d] free=0", h.State());

        Assert.Equal("d", Harness.Join(h.Service.Drop("c").Promoted));
        Assert.Equal("E[d] W[] free=0", h.State());
    }

    [Fact]
    public void Drop_without_a_waitlist_just_frees_the_seat()
    {
        var h = new Harness(capacity: 2);
        h.RegisterEligible("a");
        h.Service.Enroll("a");

        var result = h.Service.Drop("a");

        Assert.Equal(Outcome.Dropped, result.Outcome);
        Assert.Empty(result.Promoted);
        Assert.True(result.IsSuccess);
        Assert.Equal("E[] W[] free=2", h.State());
    }

    [Fact]
    public void Dropped_learner_can_re_enrol_and_queues_at_the_back()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b");
        h.EnrollAll("a", "b");
        h.Service.Drop("a");

        Assert.Equal(Outcome.Waitlisted, h.Service.Enroll("a").Outcome);
        Assert.Equal("E[b] W[a] free=0", h.State());
    }

    [Fact]
    public void Waitlisted_learner_can_leave_without_affecting_seats()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c");
        h.EnrollAll("a", "b", "c");

        var result = h.Service.Drop("b");

        Assert.Equal(Outcome.LeftWaitlist, result.Outcome);
        Assert.True(result.IsSuccess);
        Assert.Equal("E[a] W[c] free=0", h.State());
    }

    // ---- AC4: ineligible learners are never enrolled/promoted; skip-and-retain is consistent ------

    [Fact]
    public void Ineligible_learner_is_neither_enrolled_nor_waitlisted()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a");
        h.Register("x", "OTHER");

        Assert.Equal(Outcome.Ineligible, h.Service.Enroll("x").Outcome); // seat free
        h.Service.Enroll("a");
        var whenFull = h.Service.Enroll("x");

        Assert.Equal(Outcome.Ineligible, whenFull.Outcome);
        Assert.False(whenFull.IsSuccess);
        Assert.Equal("E[a] W[] free=0", h.State());
    }

    [Fact]
    public void Ineligible_learner_at_the_front_is_skipped_but_keeps_their_position()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c");
        h.EnrollAll("a", "b", "c");
        h.Register("b"); // b loses the prerequisite record while queued

        var result = h.Service.Drop("a");

        Assert.Equal("c", Harness.Join(result.Promoted));
        Assert.Equal("E[c] W[b] free=0", h.State());

        h.RegisterEligible("b"); // b regains eligibility and kept its priority
        Assert.Equal("b", Harness.Join(h.Service.Drop("c").Promoted));
    }

    [Fact]
    public void Waiter_whose_record_disappears_is_skipped_and_retained()
    {
        var learners = new ForgetfulLearnerRepository();
        var h = new Harness(capacity: 1, learners: learners);
        h.RegisterEligible("a", "b", "c");
        h.EnrollAll("a", "b", "c");
        learners.Forgotten.Add("b");

        var result = h.Service.Drop("a");

        Assert.Equal("c", Harness.Join(result.Promoted));
        Assert.Equal("E[c] W[b] free=0", h.State());
    }

    [Fact]
    public void Seat_stays_open_when_every_waiter_is_ineligible()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b");
        h.EnrollAll("a", "b");
        h.Register("b");

        var result = h.Service.Drop("a");

        Assert.Equal(Outcome.Dropped, result.Outcome);
        Assert.Empty(result.Promoted);
        Assert.Equal("E[] W[b] free=1", h.State());
    }

    [Fact]
    public void New_enrolment_into_an_open_seat_does_not_displace_an_ineligible_waiter()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c");
        h.EnrollAll("a", "b");
        h.Register("b");
        h.Service.Drop("a");

        var result = h.Service.Enroll("c");

        Assert.Equal(Outcome.Enrolled, result.Outcome);
        Assert.Empty(result.Promoted);
        Assert.Equal("E[c] W[b] free=0", h.State());
    }

    [Fact]
    public void Waiter_who_regained_eligibility_is_promoted_before_a_new_enrolment()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c");
        h.EnrollAll("a", "b");
        h.Register("b");
        h.Service.Drop("a"); // seat open, b ineligible
        h.RegisterEligible("b"); // b is eligible again

        var result = h.Service.Enroll("c");

        Assert.Equal((Outcome.Waitlisted, 1), (result.Outcome, result.WaitlistPosition!.Value));
        Assert.Equal("b", Harness.Join(result.Promoted));
        Assert.Equal("E[b] W[c] free=0", h.State());
    }

    // ---- AC5: invalid requests and repeated drops are clear no-ops --------------------------------

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a b")]
    [InlineData("a\nINJECT")]
    [InlineData("../etc")]
    [InlineData("a;b")]
    public void Invalid_identifiers_are_rejected_without_state_change(string? bad)
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b");
        h.EnrollAll("a", "b");
        var before = h.State();

        foreach (var result in new[] { h.Service.Enroll(bad), h.Service.Drop(bad) })
        {
            Assert.Equal(Outcome.InvalidRequest, result.Outcome);
            Assert.Null(result.LearnerId); // input is never echoed back
            Assert.False(result.IsSuccess);
        }

        Assert.Equal(before, h.State());
    }

    [Fact]
    public void Over_long_identifier_is_rejected()
    {
        var h = new Harness();

        Assert.Equal(Outcome.InvalidRequest, h.Service.Enroll(new string('A', 65)).Outcome);
        Assert.Equal(Outcome.InvalidRequest, h.Service.Drop(new string('A', 65)).Outcome);
    }

    [Fact]
    public void Repeated_drop_is_a_clear_no_op_and_promotes_only_once()
    {
        var h = new Harness(capacity: 1);
        h.RegisterEligible("a", "b", "c");
        h.EnrollAll("a", "b", "c");

        var first = h.Service.Drop("a");
        var second = h.Service.Drop("a");
        var third = h.Service.Drop("a");

        Assert.Equal(Outcome.Dropped, first.Outcome);
        foreach (var repeat in new[] { second, third })
        {
            Assert.Equal(Outcome.NotEnrolled, repeat.Outcome);
            Assert.False(repeat.IsSuccess);
            Assert.Empty(repeat.Promoted);
        }

        Assert.Equal("E[b] W[c] free=0", h.State());
    }

    [Fact]
    public void Drop_of_a_never_registered_learner_is_a_no_op()
    {
        var h = new Harness();
        var before = h.State();

        Assert.Equal(Outcome.NotEnrolled, h.Service.Drop("ghost").Outcome);
        Assert.Equal(before, h.State());
    }

    // ---- failure atomicity, logging and construction ----------------------------------------------

    [Fact]
    public void Policy_failure_during_promotion_never_corrupts_state()
    {
        var policy = new ExplodingPolicy("b") { Armed = false };
        var h = new Harness(capacity: 1, policy: policy);
        foreach (var id in new[] { "a", "b", "c" })
        {
            h.Register(id);
        }

        h.EnrollAll("a", "b", "c");
        policy.Armed = true;

        Assert.Throws<InvalidOperationException>(() => h.Service.Drop("a"));
        Assert.Equal("E[] W[b,c] free=1", h.State()); // seat released, queue intact, no duplicates

        policy.Armed = false;
        var result = h.Service.Enroll("a"); // reconciles on the next command
        Assert.Equal("b", Harness.Join(result.Promoted));
        Assert.Equal("E[b] W[c,a] free=0", h.State());
    }

    [Fact]
    public void Logs_the_outcome_but_never_caller_input()
    {
        var logger = new ListLogger<EnrollmentService>();
        var h = new Harness(logger: logger);

        h.Service.Enroll("bad id\nFORGED-LOG-LINE");
        h.Service.Drop("ghost");

        Assert.Contains("operation=enroll outcome=InvalidRequest", logger.Messages);
        Assert.Contains("operation=drop outcome=NotEnrolled", logger.Messages);
        Assert.DoesNotContain(logger.Messages, message => message.Contains("FORGED", StringComparison.Ordinal));
    }

    [Fact]
    public void Constructor_rejects_null_dependencies()
    {
        var offerings = new InMemoryOfferingRepository(new CourseOffering(CourseCode.Create("CS201"), 1));
        var learners = new InMemoryLearnerRepository();
        var policy = new PrerequisitePolicy();

        Assert.Throws<ArgumentNullException>(() => new EnrollmentService(null!, learners, policy));
        Assert.Throws<ArgumentNullException>(() => new EnrollmentService(offerings, null!, policy));
        Assert.Throws<ArgumentNullException>(() => new EnrollmentService(offerings, learners, null!));
    }
}
