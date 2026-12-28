using System.Globalization;

namespace FloralPatterns;

internal static class Program
{
    private const int SitesAtFullCoverage = 200;
    private const int PixelsPerAutomaticSite = 36;

    public static int Main(string[] args)
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

        if (args is [] or ["--help"] or ["-h"])
        {
            Console.WriteLine(CommandLineOptions.Usage);
            return 0;
        }

        try
        {
            var options = CommandLineOptions.Parse(args);
            var mask = ImageMask.Load(options.InputPath, options.Threshold, options.WhiteForeground);
            if (mask.PixelCount == 0)
            {
                throw new InvalidDataException("The selected mask is empty.");
            }

            var random = new Random(options.Seed);
            var siteCount = DetermineSiteCount(mask, options.SiteCount);
            var scene = PatternLayout.CreateScene(mask, siteCount, automatic: options.SiteCount is null, random);
            PatternExporter.Save(options.OutputPath, options.Format, mask, scene, options.Style, random);
            return 0;
        }
        catch (ArgumentException error)
        {
            Console.Error.WriteLine($"{error.Message} Run with --help for usage.");
            return 2;
        }
        catch (Exception error)
        {
            Console.Error.WriteLine(error.GetBaseException().Message);
            return 1;
        }
    }

    private static int DetermineSiteCount(ImageMask mask, int? requestedCount)
    {
        if (requestedCount is { } count)
        {
            return (int)Math.Min(count, mask.PixelCount);
        }

        var foregroundFraction = mask.PixelCount / ((double)mask.Width * mask.Height);
        var proportionalCount = Math.Max(1, (int)Math.Round(SitesAtFullCoverage * foregroundFraction));
        var densityLimit = Math.Max(1, mask.PixelCount / PixelsPerAutomaticSite);
        return (int)Math.Min(proportionalCount, densityLimit);
    }
}
