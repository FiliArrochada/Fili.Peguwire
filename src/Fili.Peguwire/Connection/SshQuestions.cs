namespace Fili.Peguwire.Connection;

/// <summary>What ssh asks: to trust a computer's key, or for something typed (password, passphrase, code).</summary>
public enum SshQuestionKind
{
    /// <summary>A key ssh has not seen for that computer: answered yes, or not at all.</summary>
    HostKey,
    /// <summary>Anything typed. Shown hidden, never kept, never logged.</summary>
    Secret,
}

/// <summary>A question ssh asked while connecting a saved connection.</summary>
/// <param name="Connection">The saved connection's name.</param>
/// <param name="Prompt">ssh's own words, shown as they are (they hold the fingerprint).</param>
public sealed record SshQuestion(string Connection, string Prompt)
{
    /// <summary>ssh's answer to trust a key: what a person would type at its prompt.</summary>
    public const string Yes = "yes";

    public SshQuestionKind Kind => KindOf(Prompt);

    /// <summary>
    /// A key question is ssh's yes/no confirmation: a new computer (<c>The authenticity of host …</c>,
    /// <c>(yes/no/[fingerprint])?</c>), its retry (<c>Please type 'yes', 'no' …</c>), or a key that
    /// differs from the one for its address (<c>(yes/no)?</c>). Anything else is typed.
    /// </summary>
    public static SshQuestionKind KindOf(string prompt) =>
        prompt.Contains("(yes/no", StringComparison.Ordinal)
        || prompt.Contains("authenticity of host", StringComparison.OrdinalIgnoreCase)
        || prompt.Contains("Please type 'yes'", StringComparison.Ordinal)
            ? SshQuestionKind.HostKey
            : SshQuestionKind.Secret;
}

/// <summary>
/// ssh's questions on their way to the person (ADR-0016): one at a time, waiting until a view
/// shows them. A question the person declines is not asked again for that connection until
/// <see cref="Reset"/> (the banner's Reconnect): the supervisor's first attempts would otherwise ask
/// as many times. Answers pass through and are never kept.
/// </summary>
public sealed class SshQuestions
{
    readonly SemaphoreSlim _one = new(1, 1);
    readonly HashSet<string> _declined = new(StringComparer.OrdinalIgnoreCase);
    readonly object _gate = new();
    TaskCompletionSource<Func<SshQuestion, CancellationToken, Task<string?>>> _presenter = new(TaskCreationOptions.RunContinuationsAsynchronously);

    /// <summary>
    /// Shows a question and returns the answer, or null when declined. Its token is cancelled when ssh
    /// is gone (the attempt ended): the view then closes the dialog. Set by the view once it can show one.
    /// </summary>
    public Func<SshQuestion, CancellationToken, Task<string?>>? Presenter
    {
        set
        {
            lock (_gate)
            {
                if (value is null)
                    _presenter = new(TaskCreationOptions.RunContinuationsAsynchronously);
                else if (!_presenter.TrySetResult(value))
                    (_presenter = new(TaskCreationOptions.RunContinuationsAsynchronously)).SetResult(value);
            }
        }
    }

    /// <summary>The person's answer, or null: declined now or before, or ssh went away first.</summary>
    public async Task<string?> AskAsync(SshQuestion question, CancellationToken gone)
    {
        try
        {
            await _one.WaitAsync(gone).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return null;
        }

        try
        {
            lock (_gate)
            {
                if (_declined.Contains(question.Connection))
                    return null;
            }

            Task<Func<SshQuestion, CancellationToken, Task<string?>>> presenter;
            lock (_gate)
                presenter = _presenter.Task;
            var show = await presenter.WaitAsync(gone).ConfigureAwait(false);
            var answer = await show(question, gone).ConfigureAwait(false);
            if (answer is null && !gone.IsCancellationRequested)
            {
                lock (_gate)
                    _declined.Add(question.Connection);
            }

            return gone.IsCancellationRequested ? null : answer;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        finally
        {
            _one.Release();
        }
    }

    /// <summary>The person asked to connect again: <paramref name="connection"/>'s questions are shown again.</summary>
    public void Reset(string connection)
    {
        lock (_gate)
            _declined.Remove(connection);
    }
}
