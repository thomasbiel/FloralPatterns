namespace FloralPatterns.Tests;

internal sealed class TestDirectory : IDisposable
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("FloralPatterns.Tests-");

    public string PathFor(string fileName) => Path.Combine(this.directory.FullName, fileName);

    public void Dispose() => this.directory.Delete(recursive: true);
}
