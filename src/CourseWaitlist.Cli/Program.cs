 namespace CourseWaitlist.Cli;

internal static class Program
{
    internal static int Main(string[] args) =>
        CliRunner.Run(args, Console.In, Console.Out, Console.Error);
}
