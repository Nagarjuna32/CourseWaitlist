using CourseWaitlist.Domain;

namespace CourseWaitlist.Tests;

public class CourseOfferingTests
{
    private static LearnerId Id(string value) => LearnerId.Create(value);

    private static CourseOffering NewOffering(int capacity) =>
        new(CourseCode.Create("CS201"), capacity);

    /// <summary>Capacity 1: a enrolled, b and c waitlisted.</summary>
    private static CourseOffering FullOffering()
    {
        var offering = NewOffering(1);
        offering.Place(Id("a"));
        offering.Place(Id("b"));
        offering.Place(Id("c"));
        return offering;
    }

    private static string State(CourseOffering offering) =>
        $"E[{Names(offering.Enrolled)}] W[{Names(offering.Waitlist)}] free={offering.SeatsAvailable}";

    private static string Names(IEnumerable<LearnerId> ids) => string.Join(",", ids.Select(i => i.Value));

    [Fact]
    public void Construction_exposes_configuration()
    {
        var offering = NewOffering(3);

        Assert.Equal("CS201", offering.CourseCode.Value);
        Assert.Equal(3, offering.Capacity);
        Assert.Equal("E[] W[] free=3", State(offering));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Construction_rejects_invalid_capacity(int capacity)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => NewOffering(capacity));
    }

    [Fact]
    public void Construction_rejects_null_course_code()
    {
        Assert.Throws<ArgumentNullException>(() => new CourseOffering(null!, 1));
    }

    [Fact]
    public void Place_enrols_while_seats_remain_then_waitlists_in_order()
    {
        var offering = NewOffering(2);

        Assert.Equal(Placement.Enrolled, offering.Place(Id("a")));
        Assert.Equal(Placement.Enrolled, offering.Place(Id("b")));
        Assert.Equal(Placement.Waitlisted, offering.Place(Id("c")));
        Assert.Equal(Placement.Waitlisted, offering.Place(Id("d")));
        Assert.Equal("E[a,b] W[c,d] free=0", State(offering));
    }

    [Fact]
    public void Queries_report_membership_and_one_based_position()
    {
        var offering = FullOffering();

        Assert.True(offering.IsEnrolled(Id("a")));
        Assert.False(offering.IsEnrolled(Id("b")));
        Assert.True(offering.IsWaitlisted(Id("c")));
        Assert.False(offering.IsWaitlisted(Id("a")));
        Assert.Equal(1, offering.WaitlistPosition(Id("b")));
        Assert.Equal(2, offering.WaitlistPosition(Id("c")));
        Assert.Null(offering.WaitlistPosition(Id("a")));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("b")]
    public void Place_rejects_duplicates_and_leaves_state_unchanged(string learner)
    {
        var offering = FullOffering();

        Assert.Throws<DuplicateParticipationException>(() => offering.Place(Id(learner)));
        Assert.Equal("E[a] W[b,c] free=0", State(offering));
    }

    [Fact]
    public void Place_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => NewOffering(1).Place(null!));
    }

    [Fact]
    public void Snapshots_are_copies_that_do_not_change_later()
    {
        var offering = NewOffering(1);
        offering.Place(Id("a"));
        var enrolledBefore = offering.Enrolled;
        var waitlistBefore = offering.Waitlist;

        offering.Place(Id("b"));

        Assert.Single(enrolledBefore);
        Assert.Empty(waitlistBefore);
        Assert.Single(offering.Waitlist);
    }

    [Fact]
    public void Drop_releases_the_seat_without_promoting()
    {
        var offering = FullOffering();

        offering.Drop(Id("a"));

        Assert.Equal("E[] W[b,c] free=1", State(offering));
    }

    [Theory]
    [InlineData("b")]
    [InlineData("zzz")]
    public void Drop_of_a_non_enrolled_learner_throws_and_leaves_state(string learner)
    {
        var offering = FullOffering();

        Assert.Throws<NotEnrolledException>(() => offering.Drop(Id(learner)));
        Assert.Equal("E[a] W[b,c] free=0", State(offering));
    }

    [Fact]
    public void Drop_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => NewOffering(1).Drop(null!));
    }

    [Fact]
    public void LeaveWaitlist_removes_the_learner_and_shifts_positions()
    {
        var offering = FullOffering();

        offering.LeaveWaitlist(Id("b"));

        Assert.Equal("E[a] W[c] free=0", State(offering));
        Assert.Equal(1, offering.WaitlistPosition(Id("c")));
    }

    [Theory]
    [InlineData("a")]
    [InlineData("zzz")]
    public void LeaveWaitlist_of_a_non_waitlisted_learner_throws(string learner)
    {
        var offering = FullOffering();

        Assert.Throws<NotWaitlistedException>(() => offering.LeaveWaitlist(Id(learner)));
        Assert.Equal("E[a] W[b,c] free=0", State(offering));
    }

    [Fact]
    public void LeaveWaitlist_rejects_null()
    {
        Assert.Throws<ArgumentNullException>(() => NewOffering(1).LeaveWaitlist(null!));
    }

    [Fact]
    public void PromoteNext_promotes_the_front_of_the_queue()
    {
        var offering = FullOffering();
        offering.Drop(Id("a"));

        var promoted = offering.PromoteNext(_ => true);

        Assert.Equal("b", promoted?.Value);
        Assert.Equal("E[b] W[c] free=0", State(offering));
    }

    [Fact]
    public void PromoteNext_skips_ineligible_learners_but_retains_their_position()
    {
        var offering = FullOffering();
        offering.Drop(Id("a"));

        var promoted = offering.PromoteNext(candidate => candidate.Value == "c");

        Assert.Equal("c", promoted?.Value);
        Assert.Equal("E[c] W[b] free=0", State(offering));
    }

    [Fact]
    public void PromoteNext_returns_null_and_changes_nothing_when_nobody_is_eligible()
    {
        var offering = FullOffering();
        offering.Drop(Id("a"));

        Assert.Null(offering.PromoteNext(_ => false));
        Assert.Equal("E[] W[b,c] free=1", State(offering));
    }

    [Fact]
    public void PromoteNext_returns_null_for_an_empty_waitlist()
    {
        Assert.Null(NewOffering(1).PromoteNext(_ => true));
    }

    [Fact]
    public void PromoteNext_refuses_to_exceed_capacity()
    {
        var offering = FullOffering();

        Assert.Throws<OfferingFullException>(() => offering.PromoteNext(_ => true));
        Assert.Equal("E[a] W[b,c] free=0", State(offering));
    }

    [Fact]
    public void PromoteNext_rejects_a_null_predicate()
    {
        Assert.Throws<ArgumentNullException>(() => NewOffering(1).PromoteNext(null!));
    }

    [Fact]
    public void Domain_exceptions_share_a_base_type()
    {
        Assert.IsAssignableFrom<DomainException>(new DuplicateParticipationException());
        Assert.IsAssignableFrom<DomainException>(new OfferingFullException());
        Assert.IsAssignableFrom<DomainException>(new NotEnrolledException());
        Assert.IsAssignableFrom<DomainException>(new NotWaitlistedException());
    }
}
