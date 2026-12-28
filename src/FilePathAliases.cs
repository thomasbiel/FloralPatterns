namespace FloralPatterns;

internal static class FilePathAliases
{
    public static bool ReferToSamePath(string inputPath, string outputPath, StringComparison comparison)
    {
        if (string.Equals(inputPath, outputPath, comparison))
        {
            return true;
        }

        if (!File.Exists(inputPath) || !File.Exists(outputPath))
        {
            return false;
        }

        // A link in any parent directory can give the same directory entry a different path.
        return string.Equals(ResolveLinks(new FileInfo(inputPath)), ResolveLinks(new FileInfo(outputPath)), comparison);
    }

    private static string ResolveLinks(FileSystemInfo entry)
    {
        var parent = entry is DirectoryInfo directory ? directory.Parent : ((FileInfo)entry).Directory;
        if (parent is null)
        {
            return entry.FullName;
        }

        var path = Path.Combine(ResolveLinks(parent), entry.Name);
        var target = entry is DirectoryInfo
            ? Directory.ResolveLinkTarget(path, returnFinalTarget: true)
            : File.ResolveLinkTarget(path, returnFinalTarget: true);

        return target is null ? path : ResolveLinks(target);
    }
}
