using CourseWaitlist.Domain;

namespace CourseWaitlist.Tests;

public class ValueObjectTests
{
    public static TheoryData<string> ValidIdentifiers() =>
        new() { "a", "alice", "L-1", "learner_42", "Z9", new string('A', 64) };

    public static TheoryData<string?> InvalidIdentifiers() =>
        new() { null, "", " ", "a b", "a\n", "a\nb", new string('A', 65), "a;b", "../x", "é", "a'b", "a\tb" };

    [Theory]
    [MemberData(nameof(ValidIdentifiers))]
    public void LearnerId_accepts_safe_identifiers(string value)
    {
        Assert.True(LearnerId.TryCreate(value, out var id));
        Assert.Equal(value, id!.Value);
        Assert.Equal(value, id!.ToString());
        Assert.Equal(value, LearnerId.Create(value).Value);
    }

    [Theory]
    [MemberData(nameof(InvalidIdentifiers))]
    public void LearnerId_rejects_unsafe_or_malformed_values(string? value)
    {
        Assert.False(LearnerId.TryCreate(value, out var id));
        Assert.Null(id);
        Assert.Throws<ArgumentException>(() => LearnerId.Create(value));
    }

    [Theory]
    [MemberData(nameof(ValidIdentifiers))]
    public void CourseCode_accepts_safe_identifiers(string value)
    {
        Assert.True(CourseCode.TryCreate(value, out var code));
        Assert.Equal(value, code!.Value);
        Assert.Equal(value, code!.ToString());
        Assert.Equal(value, CourseCode.Create(value).Value);
    }

    [Theory]
    [MemberData(nameof(InvalidIdentifiers))]
    public void CourseCode_rejects_unsafe_or_malformed_values(string? value)
    {
        Assert.False(CourseCode.TryCreate(value, out var code));
        Assert.Null(code);
        Assert.Throws<ArgumentException>(() => CourseCode.Create(value));
    }

    [Fact]
    public void Value_objects_compare_by_value()
    {
        Assert.Equal(LearnerId.Create("a"), LearnerId.Create("a"));
        Assert.NotEqual(LearnerId.Create("a"), LearnerId.Create("b"));
        Assert.Equal(CourseCode.Create("C1"), CourseCode.Create("C1"));
        Assert.Equal(LearnerId.Create("a").GetHashCode(), LearnerId.Create("a").GetHashCode());
    }

    [Fact]
    public void Learner_defaults_to_no_completed_courses_and_copies_input()
    {
        var courses = new List<CourseCode> { CourseCode.Create("CS101") };
        var learner = new Learner(LearnerId.Create("a"), courses);
        courses.Clear();

        Assert.Empty(new Learner(LearnerId.Create("a")).CompletedCourses);
        Assert.Single(learner.CompletedCourses);
        Assert.Equal("a", learner.Id.Value);
    }

    [Fact]
    public void Learner_rejects_null_id()
    {
        Assert.Throws<ArgumentNullException>(() => new Learner(null!));
    }
}
