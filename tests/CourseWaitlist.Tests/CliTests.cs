using CourseWaitlist.Cli;

namespace CourseWaitlist.Tests;

public class CliTests
{
    private static readonly string[] LearnerRegisteredLines =
    [
        "Learner registered.",
        "Learner registered.",
        "Learner registered.",
    ];

    private static (int Code, string[] Lines, string Error) Run(string commands, params string[] args)
    {
        using var input = new StringReader(commands);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var code = CliRunner.Run(args, input, output, error);
        var lines = output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        return (code, lines, error.ToString());
    }

    [Fact]
    public void Full_session_covers_enrol_waitlist_ineligible_and_promotion()
    {
        const string script = "learner a CS101\nlearner b CS101\nlearner c\n\nenroll a\nenroll b\nenroll c\nenroll a\nstatus\ndrop a\ndrop a\nstatus\nquit\nstatus";

        var (code, lines, error) = Run(script, "--capacity", "1", "--prereq", "CS101");

        Assert.Equal(0, code);
        Assert.Equal(string.Empty, error);
        Assert.Equal(LearnerRegisteredLines, lines[..3]);
        Assert.Equal("Enrolled: Learner enrolled.", lines[3]);
        Assert.Equal("Waitlisted: Course is full; learner added to the waitlist. (waitlist position 1)", lines[4]);
        Assert.StartsWith("Ineligible", lines[5], StringComparison.Ordinal);
        Assert.StartsWith("AlreadyEnrolled", lines[6], StringComparison.Ordinal);
        Assert.Equal("CS201: 1/1 enrolled (0 free). Enrolled: [a]. Waitlist: [b].", lines[7]);
        Assert.Equal("Dropped: Learner dropped; seat released. Promoted: b.", lines[8]);
        Assert.StartsWith("NotEnrolled", lines[9], StringComparison.Ordinal);
        Assert.Equal("CS201: 1/1 enrolled (0 free). Enrolled: [b]. Waitlist: [].", lines[10]);
        Assert.Equal(11, lines.Length); // nothing runs after 'quit'
    }

    [Fact]
    public void Exit_alias_stops_processing_and_help_lists_commands()
    {
        var (_, lines, _) = Run("help\nexit\nhelp");

        Assert.Single(lines);
        Assert.StartsWith("Commands:", lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Usage_and_error_messages()
    {
        var script = string.Join(
            '\n',
            "bogus", "learner", "learner a b c", "learner bad!id", "learner a CS101,,", "learner a bad!code",
            "enroll", "drop a b", "status now", "enroll bad!id", "status");

        var (_, lines, _) = Run(script);

        var expected = new[]
        {
            "Unknown command. Type 'help'.",
            "Usage: learner <learner-id> [codes,comma-separated]",
            "Usage: learner <learner-id> [codes,comma-separated]",
            "Invalid learner id or course code.",
            "Learner registered.",
            "Invalid learner id or course code.",
            "Usage: enroll <learner-id>",
            "Usage: drop <learner-id>",
            "Usage: status",
            "InvalidRequest: Request is invalid; no change made.",
            "CS201: 0/2 enrolled (2 free). Enrolled: []. Waitlist: [].",
        };
        Assert.Equal(expected, lines);
    }

    [Theory]
    [InlineData("--capacity", "0")]
    [InlineData("--course", "bad code")]
    [InlineData("--prereq", "bad code")]
    public void Rejects_invalid_configuration_with_exit_code_2(string option, string value)
    {
        var (code, lines, error) = Run(string.Empty, option, value);

        Assert.Equal(2, code);
        Assert.Empty(lines);
        Assert.Contains("Invalid course code", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Capacity must be a whole number.", "--capacity abc")]
    [InlineData("Capacity must be a whole number.", "--capacity -1")]
    [InlineData("Unknown option.", "--bogus x")]
    [InlineData("Every option needs a value.", "--course")]
    public void Rejects_malformed_arguments_with_exit_code_2(string expected, string arguments)
    {
        var (code, lines, error) = Run(string.Empty, arguments.Split(' '));

        Assert.Equal(2, code);
        Assert.Empty(lines);
        Assert.Contains(expected, error, StringComparison.Ordinal);
    }

    [Fact]
    public void Defaults_and_multiple_prerequisites_are_applied()
    {
        var script = "learner a CS101,MA101\nlearner b CS101\nenroll a\nenroll b\nstatus";

        var (code, lines, _) = Run(script, "--course", "CS300", "--capacity", "5", "--prereq", "CS101", "--prereq", "MA101");

        Assert.Equal(0, code);
        Assert.Equal("Enrolled: Learner enrolled.", lines[2]);
        Assert.StartsWith("Ineligible", lines[3], StringComparison.Ordinal);
        Assert.Equal("CS300: 1/5 enrolled (4 free). Enrolled: [a]. Waitlist: [].", lines[4]);

        var (_, defaults, _) = Run("status");
        Assert.Equal("CS201: 0/2 enrolled (2 free). Enrolled: []. Waitlist: [].", defaults[0]);
    }
}

[CollectionDefinition("Console", DisableParallelization = true)]
public sealed class ConsoleCollectionFixture;

/// <summary>Exercises the real process entry point; Console is process-global, hence no parallelism.</summary>
[Collection("Console")]
public class ProgramEntryPointTests
{
    [Fact]
    public void Main_runs_the_cli_against_the_process_streams()
    {
        var originalIn = Console.In;
        var originalOut = Console.Out;
        var originalError = Console.Error;
        using var input = new StringReader("help\n");
        using var output = new StringWriter();
        using var error = new StringWriter();
        try
        {
            Console.SetIn(input);
            Console.SetOut(output);
            Console.SetError(error);

            var code = Program.Main([]);

            Assert.Equal(0, code);
            Assert.Contains("Commands:", output.ToString(), StringComparison.Ordinal);
            Assert.Equal(string.Empty, error.ToString());
        }
        finally
        {
            Console.SetIn(originalIn);
            Console.SetOut(originalOut);
            Console.SetError(originalError);
        }
    }
}
