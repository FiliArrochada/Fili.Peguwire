using Fili.Peguwire.Connection;
using HerdrNet;
using Fili.Peguwire.Transport.Ssh.Host;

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
        Assert.Equal("typed", await questions.AskAsync(new SshQuestion("vm", "password: "), CancellationToken.None));
    }

    [Fact]
    public void Each_connection_runs_ssh_with_the_helper_forced_and_its_own_token()
    {
        var askpass = new SshAskpass(new SshQuestions(), null, helper: "peguwire-helper");

        var vm = askpass.For("vm")!;
        var again = askpass.For("vm")!;
        var box = askpass.For("box")!;

        Assert.Equal("peguwire-helper", vm["SSH_ASKPASS"]);
        Assert.Equal("force", vm["SSH_ASKPASS_REQUIRE"]);
        Assert.Equal(askpass.PipeName, vm[SshAskpass.PipeVariable]);
        Assert.Equal(vm[SshAskpass.TokenVariable], again[SshAskpass.TokenVariable]);
        Assert.NotEqual(vm[SshAskpass.TokenVariable], box[SshAskpass.TokenVariable]);
        Assert.Null(new SshAskpass(new SshQuestions(), null, helper: null).For("vm"));
    }

    [Fact]
    public async Task The_helper_gets_the_persons_answer_over_the_pipe()
    {
        var questions = new SshQuestions();
        SshQuestion? seen = null;
        questions.Presenter = (q, _) =>
        {
            seen = q;
            return Task.FromResult<string?>("s3cret");
        };
        await using var askpass = new SshAskpass(questions, null, helper: "peguwire-helper");
        var token = askpass.For("vm")![SshAskpass.TokenVariable]!;

        var answer = await SshAskpass.RequestAsync(askpass.PipeName, token, "dev@box's password: ", TestContext.Current.CancellationToken)
            .WaitAsync(Timeout, TestContext.Current.CancellationToken);

        Assert.Equal("s3cret", answer);
        Assert.Equal(new SshQuestion("vm", "dev@box's password: "), seen);
    }

    [Fact]
    public async Task A_declined_question_and_an_unknown_token_both_answer_nothing()
    {
        var questions = new SshQuestions();
        var shown = 0;
        questions.Presenter = (_, _) =>
        {
            shown++;
            return Task.FromResult<string?>(null);
        };
        await using var askpass = new SshAskpass(questions, null, helper: "peguwire-helper");
        var token = askpass.For("vm")![SshAskpass.TokenVariable]!;

        Assert.Null(await SshAskpass.RequestAsync(askpass.PipeName, token, NewHost, TestContext.Current.CancellationToken)
            .WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.Null(await SshAskpass.RequestAsync(askpass.PipeName, "not-a-token", NewHost, TestContext.Current.CancellationToken)
            .WaitAsync(Timeout, TestContext.Current.CancellationToken));
        Assert.Equal(1, shown);
    }

    [Fact]
    public async Task A_helper_that_goes_away_closes_its_dialog()
    {
        var questions = new SshQuestions();
        var opened = new TaskCompletionSource();
        var closed = new TaskCompletionSource();
        questions.Presenter = async (_, gone) =>
        {
            opened.TrySetResult();
            await Task.Delay(-1, gone).ContinueWith(_ => closed.TrySetResult(), TaskScheduler.Default);
            return null;
        };
        await using var askpass = new SshAskpass(questions, null, helper: "peguwire-helper");
        var token = askpass.For("vm")![SshAskpass.TokenVariable]!;
        using var helper = new CancellationTokenSource();

        var asking = SshAskpass.RequestAsync(askpass.PipeName, token, "password: ", helper.Token);
        await opened.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await helper.CancelAsync();   // the helper's pipe closes, as when ssh ends it

        await closed.Task.WaitAsync(Timeout, TestContext.Current.CancellationToken);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => asking);
    }

    [Fact]
    public void A_hidden_answer_reaches_UI_Automation_only_as_bullets()
    {
        // Avalonia 12 has no password flag for automation; what a screen reader or any other UIA
        // client can read is the box's value, and that must never be the answer.
        var box = new Avalonia.Controls.TextBox { PasswordChar = '•', Text = "s3cret" };

        var value = Avalonia.Automation.Peers.ControlAutomationPeer.CreatePeerForElement(box)
            .GetProvider<Avalonia.Automation.Provider.IValueProvider>()?.Value;

        Assert.Equal("••••••", value);
    }

    [Fact]
    public void A_command_asks_through_the_app_with_time_to_answer_and_nothing_else_does()
    {
        var askpass = new SshAskpass(new SshQuestions(), null, helper: "peguwire-helper");
        var command = new HerdrOptions { Command = ["ssh", "box", "hc", "connect"], Connection = Connection.MachineFactory.ConnectionOptions() };
        var local = new HerdrOptions { Connection = Connection.MachineFactory.ConnectionOptions() };

        MachineFactory.AskThrough(command, "box", askpass);
        MachineFactory.AskThrough(local, "box", askpass);

        Assert.Equal("force", command.CommandEnvironment!["SSH_ASKPASS_REQUIRE"]);
        Assert.Equal(MachineFactory.AskingHandshake, command.Connection.HandshakeTimeout);
        Assert.NotEmpty(command.Connection.RequiredMethods);
        Assert.Null(local.CommandEnvironment);
        Assert.Equal(TimeSpan.FromSeconds(10), local.Connection.HandshakeTimeout);
    }

    [Fact]
    public async Task Closing_the_app_disposes_the_helper_twice_without_a_throw()
    {
        // The desktop registers it as itself and as ICommandEnvironment: the container disposes both.
        var askpass = new SshAskpass(new SshQuestions(), null, helper: "peguwire-helper");
        askpass.For("vm"); // listening, as after a saved connection was used

        await askpass.DisposeAsync();
        await askpass.DisposeAsync();
    }
}
