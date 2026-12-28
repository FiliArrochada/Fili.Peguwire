using Fili.Peguwire.Common;

namespace Fili.Peguwire.UnitTests;

/// <summary>One desktop app per person and settings file: a later start brings the first forward and exits.</summary>
public class SingleInstanceTests
{
    static string NewKey() => "peguwire-app-test-" + Guid.NewGuid().ToString("N")[..12];

    [Fact]
    public void The_key_is_the_person_the_session_and_the_settings_file()
    {
        var file = Path.Combine(Path.GetTempPath(), "Peguwire", "settings.json");
        var key = SingleInstance.KeyFor(file, "ana", 1, windows: true);
        Assert.StartsWith("peguwire-app-", key);
        Assert.Equal(key, SingleInstance.KeyFor(file.ToUpperInvariant(), "ana", 1, windows: true));
        Assert.NotEqual(SingleInstance.KeyFor(file, "ana", 1, windows: false), SingleInstance.KeyFor(file.ToUpperInvariant(), "ana", 1, windows: false));
        Assert.NotEqual(key, SingleInstance.KeyFor(file, "rui", 1, windows: true));
        Assert.NotEqual(key, SingleInstance.KeyFor(file, "ana", 2, windows: true));
        Assert.NotEqual(key, SingleInstance.KeyFor(file + ".scratch", "ana", 1, windows: true));
    }

    [Fact]
    public void A_later_start_brings_the_first_forward_and_exits_and_once_it_ends_the_next_is_the_app()
    {
        var key = NewKey();
        var shown = 0;
        var first = SingleInstance.Claim(key, TimeSpan.FromSeconds(5));
        Assert.NotNull(first);
        string? heard = "none yet";
        first.Listen(link =>
        {
            Volatile.Write(ref heard, link);
            Interlocked.Increment(ref shown);
        });

        Assert.Null(SingleInstance.Claim(key, TimeSpan.FromSeconds(5)));
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref shown) == 1, TimeSpan.FromSeconds(10)));
        Assert.Null(Volatile.Read(ref heard));
        // A start from a notification's link passes it on.
        var link = NotificationLink.For("local/t5");
        Assert.Null(SingleInstance.Claim(key, TimeSpan.FromSeconds(5), link));
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref shown) == 2, TimeSpan.FromSeconds(10)));
        Assert.Equal(link, Volatile.Read(ref heard));

        first.Dispose();
        using var next = SingleInstance.Claim(key, TimeSpan.FromSeconds(1));
        Assert.NotNull(next);
    }

    [Fact]
    public void Once_the_first_ends_the_next_start_is_the_one_that_answers()
    {
        var key = NewKey();
        var first = SingleInstance.Claim(key, TimeSpan.FromSeconds(5))!;
        var firstShown = 0;
        first.Listen(_ => Interlocked.Increment(ref firstShown));
        // It answers one start first, so it is listening on the pipe it made after that one when it ends.
        Assert.Null(SingleInstance.Claim(key, TimeSpan.FromSeconds(5)));
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref firstShown) == 1, TimeSpan.FromSeconds(10)));
        first.Dispose();

        using var next = SingleInstance.Claim(key, TimeSpan.FromSeconds(1));
        Assert.NotNull(next);
        var nextShown = 0;
        next.Listen(_ => Interlocked.Increment(ref nextShown));

        Assert.Null(SingleInstance.Claim(key, TimeSpan.FromSeconds(5))); // heard: the next one listens
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref nextShown) == 1, TimeSpan.FromSeconds(10)));
        Assert.Equal(1, Volatile.Read(ref firstShown));   // ended: never heard again
    }

    [Fact]
    public void A_caller_that_says_something_else_or_nothing_is_not_a_start_and_the_next_is_still_heard()
    {
        var key = NewKey();
        using var first = SingleInstance.Claim(key, TimeSpan.FromSeconds(5))!;
        var shown = 0;
        first.Listen(_ => Interlocked.Increment(ref shown));

        using (var silent = new System.IO.Pipes.NamedPipeClientStream(".", key, System.IO.Pipes.PipeDirection.Out))
            silent.Connect(5000); // closes having said nothing
        using (var other = new System.IO.Pipes.NamedPipeClientStream(".", key, System.IO.Pipes.PipeDirection.Out))
        {
            other.Connect(5000);
            other.Write("showing\n"u8);
        }

        Assert.Null(SingleInstance.Claim(key, TimeSpan.FromSeconds(5)));
        Assert.True(SpinWait.SpinUntil(() => Volatile.Read(ref shown) == 1, TimeSpan.FromSeconds(10)));
        Thread.Sleep(200);
        Assert.Equal(1, Volatile.Read(ref shown)); // only the real start
    }

    [Fact]
    public void It_is_listening_as_soon_as_Listen_returns_whatever_the_thread_pool_is_doing()
    {
        // The flaky runs: the pipe was made on the thread pool, missing for seconds while the pool was busy.
        var key = NewKey();
        using var first = SingleInstance.Claim(key, TimeSpan.FromSeconds(5))!;
        first.Listen(_ => { });

        using var start = new System.IO.Pipes.NamedPipeClientStream(".", key, System.IO.Pipes.PipeDirection.Out);
        start.Connect(0);   // one try, no waiting for it to appear

        Assert.True(start.IsConnected);
    }

    [Fact]
    public void A_first_that_never_answers_does_not_keep_a_later_start_from_opening()
    {
        var key = NewKey();
        using var stuck = SingleInstance.Claim(key, TimeSpan.FromSeconds(1));
        Assert.NotNull(stuck);

        using var later = SingleInstance.Claim(key, TimeSpan.FromMilliseconds(300));
        Assert.NotNull(later);
    }

    [Fact]
    public void Only_a_plain_desktop_start_is_one_app()
    {
        // Program decides; one-computer runs (--profile, --local, --session, --demo) must open beside it.
        var source = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Fili.Peguwire.Desktop", "Program.cs"));
        Assert.Matches(@"if \(allComputers\)\s*\{[^}]*SingleInstance\.Claim\(", source);
    }

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Fili.Peguwire.sln")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("The repository root was not found.");
    }
}
