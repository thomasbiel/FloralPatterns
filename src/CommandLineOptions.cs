using System.Globalization;

namespace FloralPatterns;

internal sealed record CommandLineOptions(
    string InputPath,
    string OutputPath,
    PatternFileFormat Format,
    bool WhiteForeground,
    int Threshold,
    int? SiteCount,
    MotifStyle Style,
    int Seed)
{
    private const int DefaultThreshold = 127;
    private const int DefaultSeed = 0x5EED;
    private const int MaximumSiteCount = 1000;

    public const string Usage = """
        FloralPatterns <input-image> <output.png|output.svg> [options]

          --foreground black|white  Image region to fill (black by default)
          --threshold 0–255         Brightness threshold (127 by default)
          --count 1–1000            Number of Voronoi cells (automatic by default)
          --preset 1|2|3            Fan-shaped flowers, rosettes, or layered flowers
          --seed INTEGER            Random seed (24301 by default)
          -h, --help                Show this help
        """;

    public static CommandLineOptions Parse(string[] args)
    {
        var paths = new List<string>(2);
        var seenOptions = new HashSet<string>();
        var whiteForeground = false;
        var threshold = DefaultThreshold;
        int? siteCount = null;
        var style = MotifStyle.Fan;
        var seed = DefaultSeed;
        var endOfOptions = false;

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if (!endOfOptions && argument == "--")
            {
                endOfOptions = true;
                continue;
            }

            if (endOfOptions || !argument.StartsWith('-'))
            {
                paths.Add(argument);
                continue;
            }

            if (argument is not ("--foreground" or "--threshold" or "--count" or "--preset" or "--seed"))
            {
                throw new ArgumentException($"Unknown option `{argument}`.");
            }

            if (!seenOptions.Add(argument))
            {
                throw new ArgumentException($"Option `{argument}` was specified more than once.");
            }

            index++;
            if (index == args.Length)
            {
                throw new ArgumentException($"Option `{argument}` requires a value.");
            }

            var value = args[index];
            switch (argument)
            {
                case "--foreground":
                    whiteForeground = value switch
                    {
                        "black" => false,
                        "white" => true,
                        _ => throw new ArgumentException("Option `--foreground` requires `black` or `white`.")
                    };
                    break;
                case "--threshold":
                    threshold = ReadInteger(argument, value, byte.MinValue, byte.MaxValue);
                    break;
                case "--count":
                    siteCount = ReadInteger(argument, value, 1, MaximumSiteCount);
                    break;
                case "--preset":
                    style = (MotifStyle)ReadInteger(argument, value, (int)MotifStyle.Fan, (int)MotifStyle.Layered);
                    break;
                case "--seed":
                    seed = ReadInteger(argument, value, int.MinValue, int.MaxValue);
                    break;
            }
        }

        var (inputPath, outputPath, format) = ParsePaths(paths);
        return new CommandLineOptions(inputPath, outputPath, format, whiteForeground, threshold, siteCount, style, seed);
    }

    private static (string InputPath, string OutputPath, PatternFileFormat Format) ParsePaths(List<string> paths)
    {
        if (paths.Count != 2)
        {
            throw new ArgumentException("An input image and an output path are required.");
        }

        var inputPath = Path.GetFullPath(paths[0]);
        var outputPath = Path.GetFullPath(paths[1]);
        var comparison = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        if (FilePathAliases.ReferToSamePath(inputPath, outputPath, comparison))
        {
            throw new ArgumentException("The input and output must be different files.");
        }

        var format = Path.GetExtension(outputPath).ToLowerInvariant() switch
        {
            ".png" => PatternFileFormat.Png,
            ".svg" => PatternFileFormat.Svg,
            _ => throw new ArgumentException("The output file must have a .png or .svg extension.")
        };
        
        return (inputPath, outputPath, format);
    }

    private static int ReadInteger(string option, string value, int minimum, int maximum)
    {
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number)
            && number >= minimum && number <= maximum)
        {
            return number;
        }

        throw new ArgumentException($"`{option}` requires an integer from {minimum} to {maximum}.");
    }
}
