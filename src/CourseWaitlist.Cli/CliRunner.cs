using System.Globalization;
using CourseWaitlist.Application;
using CourseWaitlist.Domain;
using CourseWaitlist.Infrastructure;

namespace CourseWaitlist.Cli;

/// <summary>
/// Thin adapter and composition root: parses text, calls the service and prints results. It contains no
/// business rules. Commands: <c>learner &lt;id&gt; [codes]</c>, <c>enroll</c>, <c>drop</c>, <c>status</c>,
/// <c>help</c>, <c>quit</c>.
/// </summary>
internal static class CliRunner
{
    private const string HelpText =
        "Commands: learner <id> [codes,comma-separated] | enroll <id> | drop <id> | status | quit";

    private const string InvalidLearner = "Invalid learner id or course code.";

    internal static int Run(IReadOnlyList<string> args, TextReader input, TextWriter output, TextWriter error)
    {
        var options = CliOptions.Parse(args, out var parseError);
        if (options is null)
        {
            error.WriteLine(parseError);
            return 2;
        }

        var context = BuildContext(options);
        if (context is null)
        {
            error.WriteLine("Invalid course code, capacity or prerequisite.");
            return 2;
        }

        string? line;
        while ((line = input.ReadLine()) is not null)
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (trimmed is "quit" or "exit")
            {
                break;
            }

            output.WriteLine(Execute(context, trimmed));
        }

        return 0;
    }

    /// <summary>Wires the object graph - the only place concrete classes are chosen.</summary>
    private static CliContext? BuildContext(CliOptions options)
    {
        if (options.Capacity < 1 || !CourseCode.TryCreate(options.Course, out var course))
        {
            return null;
        }

        List<CourseCode> prerequisites = [];
        foreach (var raw in options.Prerequisites)
        {
            if (!CourseCode.TryCreate(raw, out var code))
            {
                return null;
            }

            prerequisites.Add(code);
        }

        var learners = new InMemoryLearnerRepository();
        var service = new EnrollmentService(
            new InMemoryOfferingRepository(new CourseOffering(course, options.Capacity)),
            learners,
            new PrerequisitePolicy(prerequisites));
        return new CliContext(service, learners);
    }

    private static string Execute(CliContext context, string line)
    {
        var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var arguments = parts[1..];
        return parts[0] switch
        {
            "learner" => RegisterLearner(context, arguments),
            "enroll" => arguments.Length == 1
                ? Format(context.Service.Enroll(arguments[0]))
                : "Usage: enroll <learner-id>",
            "drop" => arguments.Length == 1
                ? Format(context.Service.Drop(arguments[0]))
                : "Usage: drop <learner-id>",
            "status" => arguments.Length == 0
                ? FormatStatus(context.Service.Snapshot())
                : "Usage: status",
            "help" => HelpText,
            _ => "Unknown command. Type 'help'.",
        };
    }

    private static string RegisterLearner(CliContext context, string[] arguments)
    {
        if (arguments.Length is < 1 or > 2)
        {
            return "Usage: learner <learner-id> [codes,comma-separated]";
        }

        if (!LearnerId.TryCreate(arguments[0], out var id))
        {
            return InvalidLearner;
        }

        List<CourseCode> completed = [];
        if (arguments.Length == 2)
        {
            foreach (var raw in arguments[1].Split(',', StringSplitOptions.RemoveEmptyEntries))
            {
                if (!CourseCode.TryCreate(raw, out var code))
                {
                    return InvalidLearner;
                }

                completed.Add(code);
            }
        }

        context.Learners.Save(new Learner(id, completed));
        return "Learner registered.";
    }

    private static string Format(OperationResult result)
    {
        var text = string.Create(CultureInfo.InvariantCulture, $"{result.Outcome}: {result.Message}");
        if (result.WaitlistPosition is { } position)
        {
            text += string.Create(CultureInfo.InvariantCulture, $" (waitlist position {position})");
        }

        if (result.Promoted.Count > 0)
        {
            var promoted = string.Join(", ", result.Promoted);
            text += $" Promoted: {promoted}.";
        }

        return text;
    }

    private static string FormatStatus(OfferingSnapshot snapshot)
    {
        var enrolled = string.Join(", ", snapshot.Enrolled);
        var waitlist = string.Join(", ", snapshot.Waitlist);
        var counts = string.Create(
            CultureInfo.InvariantCulture,
            $"{snapshot.Enrolled.Count}/{snapshot.Capacity} enrolled ({snapshot.SeatsAvailable} free)");
        return $"{snapshot.CourseCode}: {counts}. Enrolled: [{enrolled}]. Waitlist: [{waitlist}].";
    }

    private sealed record CliContext(EnrollmentService Service, ILearnerRepository Learners);
}
