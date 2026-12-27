using Fili.Peguwire.Connection;

namespace Fili.Peguwire.UnitTests;

/// <summary>ssh's questions reach the person through the app, one at a time, and never twice after a no (ADR-0016).</summary>
public class SshQuestionsTests
{
    static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

    // What OpenSSH 9 and 10 pass to SSH_ASKPASS (the first one is several lines in one argument).
    const string NewHost = "The authenticity of host '[127.0.0.1]:2222 ([127.0.0.1]:2222)' can't be established.\n"
        + "ED25519 key fingerprint is SHA256:abcdefghijklmnopqrstuvwxyz0123456789ABCDEFG.\n"
        + "This key is not known by any other names.\n"
        + "Are you sure you want to continue connecting (yes/no/[fingerprint])? ";

    [Theory]
    [InlineData(NewHost, SshQuestionKind.HostKey)]
    [InlineData("Please type 'yes', 'no' or the fingerprint: ", SshQuestionKind.HostKey)]
    [InlineData("Warning: the ED25519 host key for 'box' differs from the key for the IP address '10.0.0.5'\nAre you sure you want to continue connecting (yes/no)? ", SshQuestionKind.HostKey)]
    [InlineData("dev@127.0.0.1's password: ", SshQuestionKind.Secret)]
    [InlineData("Enter passphrase for key 'C:\\keys\\id_ed25519': ", SshQuestionKind.Secret)]
    [InlineData("Verification code: ", SshQuestionKind.Secret)]
    public void It_tells_a_key_question_from_a_typed_one(string prompt, SshQuestionKind kind) =>
        Assert.Equal(kind, SshQuestion.KindOf(prompt));

    [Fact]
    public async Task A_question_waits_for_a_view_to_show_it()
    {
        var questions = new SshQuestions();
        var asked = questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(asked.IsCompleted);

        questions.Presenter = (_, _) => Task.FromResult<string?>("typed");

        Assert.Equal("typed", await asked.WaitAsync(Timeout, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task A_declined_connection_is_not_asked_again_until_the_person_reconnects()
    {
        var questions = new SshQuestions();
        var shown = 0;
        string? next = null;
        questions.Presenter = (_, _) =>
        {
            shown++;
            return Task.FromResult(next);
        };

        Assert.Null(await questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None));
        next = "typed";
        Assert.Null(await questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None));
        Assert.Equal(1, shown);
        // Another connection still asks.
        Assert.Equal("typed", await questions.AskAsync(new SshQuestion("box", "password: "), CancellationToken.None));

        questions.Reset("vm");

        Assert.Equal("typed", await questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None));
        Assert.Equal(3, shown);
    }

    [Fact]
    public async Task When_ssh_goes_away_the_dialog_is_told_and_nothing_counts_as_declined()
    {
        var questions = new SshQuestions();
        var closed = new TaskCompletionSource();
        questions.Presenter = async (_, gone) =>
        {
            await Task.Delay(-1, gone).ContinueWith(_ => closed.TrySetResult(), TaskScheduler.Default);
            return null;
        };
        using var gone = new CancellationTokenSource();

        var asked = questions.AskAsync(new SshQuestion("vm", "password: "), gone.Token);
        await gone.CancelAsync();

        await closed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Null(await asked.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        // Not a no from the person: the next attempt asks again.
        questions.Presenter = (_, _) => Task.FromResult<string?>("typed");
        Assert.Equal("typed", await questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None)
            .WaitAsync(Timeout, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Two_questions_are_shown_one_at_a_time()
    {
        var questions = new SshQuestions();
        var first = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var shown = new List<string>();
        questions.Presenter = (q, _) =>
        {
            shown.Add(q.Connection);
            return q.Connection == "vm" ? first.Task : Task.FromResult<string?>("second");
        };

        var a = questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None);
        var b = questions.AskAsync(new SshQuestion("box", "password: "), CancellationToken.None);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Equal(["vm"], shown); // the second waits for the first's answer
        first.SetResult("first");

        Assert.Equal("first", await a.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.Equal("second", await b.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.Equal(["vm", "box"], shown);
    }

    [Fact]
    public async Task A_view_gone_leaves_questions_waiting_for_the_next_one()
    {
        var questions = new SshQuestions();
        questions.Presenter = (_, _) => Task.FromResult<string?>("old");
        questions.Presenter = null;

        var asked = questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(asked.IsCompleted);
        questions.Presenter = (_, _) => Task.FromResult<string?>("new");
        questions.Presenter = (_, _) => Task.FromResult<string?>("newest"); // a view set again replaces it

        Assert.Equal("new", await asked.WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.Equal("newest", await questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None)
            .WaitAsync(Timeout, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Ssh_gone_before_its_turn_is_no_answer_and_no_decline()
    {
        var questions = new SshQuestions();
        var first = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        questions.Presenter = (q, _) => q.Connection == "vm" ? first.Task : Task.FromResult<string?>("typed");
        var a = questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None);
        using var gone = new CancellationTokenSource();

        var b = questions.AskAsync(new SshQuestion("box", "password: "), gone.Token);
        await gone.CancelAsync();

        Assert.Null(await b.WaitAsync(Timeout, TestContext.Current.CancellationToken)); // gone while waiting its turn
        first.SetResult("first");
        await a.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        Assert.Equal("typed", await questions.AskAsync(new SshQuestion("box", "password: "), CancellationToken.None));
    }
}
