namespace Fili.Peguwire.UnitTests;

/// <summary>
/// A new, empty folder under the system's temp folder, made at once, deleted with everything in it on
/// <see cref="Dispose"/>. Use it with <c>using</c> or as a field the test class disposes, so a failing test
/// cleans up too.
/// </summary>
/// <remarks>
/// Dispose never throws: xUnit counts a cleanup failure as an error that <c>dotnet test</c> still reports as
/// passed. A folder already gone is fine, and one a file is still held open in (a log the code under test
/// keeps) is retried briefly, then left for the system to clear.
/// </remarks>
sealed class TempFolder(string prefix = "peguwire-") : IDisposable
{
    /// <summary>The folder's full path.</summary>
    public string Path { get; } = Directory.CreateTempSubdirectory(prefix).FullName;

    public void Dispose()
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                if (Directory.Exists(Path))
                    Directory.Delete(Path, recursive: true);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt == 3)
                    return;
                Thread.Sleep(50 * attempt);
            }
        }
    }
}
