using System.Globalization;

namespace FloralPatterns.Tests;

internal static class CliInvocation
{
    public static (int ExitCode, string Output, string Error) Run(params string[] args)
    {
        var previousOutput = Console.Out;
        var previousError = Console.Error;
        var previousCulture = CultureInfo.CurrentUICulture;
        using var output = new StringWriter(CultureInfo.InvariantCulture);
        using var error = new StringWriter(CultureInfo.InvariantCulture);
        try
        {
            Console.SetOut(output);
            Console.SetError(error);
            var exitCode = Program.Main(args);
            return (exitCode, output.ToString(), error.ToString());
        }
        finally
        {
            Console.SetOut(previousOutput);
            Console.SetError(previousError);
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }
}
