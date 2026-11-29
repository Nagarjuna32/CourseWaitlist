using System.Globalization;

namespace CourseWaitlist.Cli;

/// <summary>Parsed command-line options. Error messages are constants and never echo the arguments.</summary>
internal sealed record CliOptions(string Course, int Capacity, IReadOnlyList<string> Prerequisites)
{
    internal const string DefaultCourse = "CS201";
    internal const int DefaultCapacity = 2;

    /// <summary>Parses <c>--course X --capacity N --prereq P</c> (repeatable); null plus <paramref name="error"/> on failure.</summary>
    internal static CliOptions? Parse(IReadOnlyList<string> args, out string? error)
    {
        var course = DefaultCourse;
        var capacity = DefaultCapacity;
        List<string> prerequisites = [];
        error = null;

        for (var index = 0; index < args.Count; index += 2)
        {
            if (index + 1 >= args.Count)
            {
                error = "Every option needs a value.";
                return null;
            }

            var value = args[index + 1];
            switch (args[index])
            {
                case "--course":
                    course = value;
                    break;
                case "--capacity":
                    if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out capacity))
                    {
                        error = "Capacity must be a whole number.";
                        return null;
                    }

                    break;
                case "--prereq":
                    prerequisites.Add(value);
                    break;
                default:
                    error = "Unknown option.";
                    return null;
            }
        }

        return new CliOptions(course, capacity, prerequisites);
    }
}
