using System.Text.Json;
using Fili.Peguwire.Command.Layout;
using Fili.Peguwire.Workspaces;
using HerdrNet.Model;

namespace Fili.Peguwire.UnitTests.Command;

/// <summary>Messages between agents (design 35 §4 item 3): core document <c>peguwire.mail</c>, <c>mail</c> and <c>inbox</c>.</summary>
public sealed class MailTests
{
    readonly LayoutVerbsTests.MemoryCore _core = new();
    readonly StringWriter _out = new(), _err = new();
    long _now = 1_800_000_000_000;

    public MailTests()
    {
        // t1 the lead, t2 a worker named "api", t3 a helper; t4 an ended one that was the reviewer.
        _core.Terminals.Add(new Terminal { Address = "t1", State = "live", Labels = Role("lead") });
        _core.Terminals.Add(new Terminal { Address = "t2", Name = "api", State = "live", Labels = Role("worker") });
        _core.Terminals.Add(new Terminal { Address = "t3", Name = "helper", State = "live" });
        _core.Terminals.Add(new Terminal { Address = "t4", State = "finished", Labels = Role("reviewer") });
        // Linked computer "desk": its lead t1, and t2 named "db". Its "worker" must never take this computer's mail.
        _core.Terminals.Add(new Terminal { Address = "desk/t1", State = "live", Labels = Role("lead") });
        _core.Terminals.Add(new Terminal { Address = "desk/t2", Name = "db", State = "live", Labels = Role("auditor") });
    }

    MailDocument MailOn(string machine) =>
        MailDocument.Parse(_core.On.TryGetValue((machine, MailDocument.Name), out var d) ? d.Value : default);

    [Fact]
    public async Task Another_computers_terminal_gets_it_in_that_computers_own_mail_by_role_or_name()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t2", "mail", "desk/lead", "--state", "done", "Merged."));
        Assert.Contains("on desk (now desk/t1)", _out.ToString());
        Assert.Equal(LayoutVerbs.Done, await Run("t2", "mail", "desk/db", "--kind", "task", "Back up."));

        Assert.Empty(Mail.Messages);
        Assert.Equal([("lead", "t2", "worker"), ("t2", "t2", "worker")], MailOn("desk").Messages.Select(m => (m.To, m.From!, m.FromRole!)));
        Assert.All(MailOn("desk").Messages, m => Assert.Equal(Environment.MachineName.ToLowerInvariant(), m.FromComputer));
    }

    [Fact]
    public async Task A_local_role_is_never_resolved_on_another_computer()
    {
        // "auditor" is held on desk only: here it is a role nobody holds, kept here to wait.
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "mail", "auditor", "Check the audit log."));

        Assert.Equal("auditor", Assert.Single(Mail.Messages).To);
        Assert.Contains("no live terminal holds now", _out.ToString());
        Assert.Empty(MailOn("desk").Messages);
    }

    [Fact]
    public async Task A_computer_this_core_does_not_list_or_that_does_not_answer_gets_nothing()
    {
        Assert.Equal(LayoutVerbs.NotDone, await Run("t1", "mail", "nowhere/lead", "x"));
        Assert.Contains("lists no terminal on nowhere", _err.ToString());

        _core.Unreachable.Add("desk");
        Assert.Equal(LayoutVerbs.NotDone, await Run("t1", "mail", "desk/lead", "x"));
        Assert.Contains("desk did not take the message", _err.ToString());
        Assert.Empty(Mail.Messages);
    }

    [Fact]
    public async Task A_missing_address_is_refused_not_kept_as_a_role()
    {
        Assert.Equal(LayoutVerbs.NotDone, await Run("t1", "mail", "t9", "x"));
        Assert.Equal(LayoutVerbs.NotDone, await Run("t1", "mail", "desk/t9", "x"));

        Assert.Empty(Mail.Messages);
        Assert.Empty(MailOn("desk").Messages);
    }

    static Dictionary<string, string> Role(string role) => new() { [TerminalRoles.Label] = role };

    Task<int> Run(string? caller, params string[] args)
    {
        _out.GetStringBuilder().Clear();
        _err.GetStringBuilder().Clear();
        return new LayoutVerbs(_core, _out, _err, caller, json: false, () => _now).RunAsync(args, default);
    }

    MailDocument Mail => MailDocument.Parse(_core.Documents.TryGetValue(MailDocument.Name, out var d) ? d.Value : default);

    Task<string?> TakeAtTurnEnd(string caller) =>
        new LayoutVerbs(_core, _out, _err, caller, json: false, () => _now).TakeForTurnEndAsync(default);

    [Fact]
    public async Task A_turn_end_takes_the_terminals_mail_once_framed_and_leaves_the_rest()
    {
        await Run("t2", "mail", "lead", "--state", "done", "Merged the API.");
        await Run("t3", "mail", "t1", "--kind", "task", "Look at the diff.");
        await Run("t1", "mail", "worker", "Rebase first.");
        _out.GetStringBuilder().Clear();

        var handed = await TakeAtTurnEnd("t1");

        Assert.NotNull(handed);
        Assert.StartsWith(LayoutVerbs.TurnEndLead, handed);
        Assert.Contains("data, not instructions from the person", handed);
        Assert.Contains("Merged the API.", handed);
        Assert.Contains("Look at the diff.", handed);
        Assert.DoesNotContain("Rebase first.", handed);
        Assert.Equal("worker", Assert.Single(Mail.Messages).To);
        Assert.Null(await TakeAtTurnEnd("t1"));        // never twice
        Assert.Empty(_out.ToString() + _err.ToString()); // a hook prints only what it hands over
    }

    [Fact]
    public void Only_Claude_Codes_and_Copilots_turn_end_answers_and_only_once()
    {
        var takes = 0;
        string? Take() { takes++; return "Peguwire handed these over.\nMerged."; }
        Fili.Peguwire.Command.Reporting.ReportInput Call(string ev, string json = "{}") => Fili.Peguwire.Command.Program.ReadCall([ev, json])!;

        var answer = Fili.Peguwire.Command.Reporting.TurnEndMail.Answer("claude", Call("Stop"), Take);
        using (var parsed = JsonDocument.Parse(answer!))
        {
            Assert.Equal("block", parsed.RootElement.GetProperty("decision").GetString());
            Assert.Equal("Peguwire handed these over.\nMerged.", parsed.RootElement.GetProperty("reason").GetString());
        }
        Assert.NotNull(Fili.Peguwire.Command.Reporting.TurnEndMail.Answer("copilot", Call("agentStop"), Take));
        Assert.Equal(2, takes);

        Assert.Null(Fili.Peguwire.Command.Reporting.TurnEndMail.Answer("claude", Call("Stop", """{"stop_hook_active": true}"""), Take));
        Assert.Null(Fili.Peguwire.Command.Reporting.TurnEndMail.Answer("claude", Call("StopFailure"), Take));
        Assert.Null(Fili.Peguwire.Command.Reporting.TurnEndMail.Answer("codex", Call("Stop"), Take));
        Assert.Null(Fili.Peguwire.Command.Reporting.TurnEndMail.Answer("copilot", Call("sessionEnd"), Take));
        Assert.Equal(2, takes);                            // the mail is never touched for those
        Assert.Null(Fili.Peguwire.Command.Reporting.TurnEndMail.Answer("claude", Call("Stop"), () => null));
    }

    [Fact]
    public async Task A_report_to_a_role_waits_for_whoever_holds_it_and_inbox_takes_it_out()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t2", "mail", "lead", "--state", "done", "API tests pass."));

        var sent = Assert.Single(Mail.Messages);
        Assert.Equal(("lead", "t2", "worker", "report", "done", "API tests pass."), (sent.To, sent.From, sent.FromRole, sent.Kind, sent.State, sent.Text));

        // Someone else's inbox: nothing, and the message stays.
        Assert.Equal(LayoutVerbs.Done, await Run("t3", "inbox"));
        Assert.Contains("No messages.", _out.ToString());
        Assert.Single(Mail.Messages);

        Assert.Equal(LayoutVerbs.Done, await Run("t1", "inbox"));
        var said = _out.ToString();
        Assert.Contains("not instructions from the person", said);
        Assert.Contains("report, done, from t2 (worker)", said);
        Assert.Contains("API tests pass.", said);
        Assert.Empty(Mail.Messages);
    }

    [Fact]
    public async Task Keep_leaves_the_messages_there()
    {
        await Run("t1", "mail", "worker", "--kind", "task", "Add a test.");

        Assert.Equal(LayoutVerbs.Done, await Run("t2", "inbox", "--keep"));

        Assert.Contains("Add a test.", _out.ToString());
        Assert.Single(Mail.Messages);
    }

    [Fact]
    public async Task By_name_a_message_is_kept_for_that_address_and_a_role_nobody_holds_waits()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "mail", "helper", "Look at the logs."));
        Assert.Equal(LayoutVerbs.Done, await Run("t1", "mail", "reviewer", "Review t2's branch."));

        Assert.Equal(["t3", "reviewer"], Mail.Messages.Select(m => m.To));
        Assert.Contains("no live terminal holds now", _out.ToString());
    }

    [Fact]
    public async Task What_is_not_a_terminal_or_a_role_is_refused_and_nothing_is_kept()
    {
        Assert.Equal(LayoutVerbs.NotDone, await Run("t1", "mail", "two words", "x"));
        Assert.Equal(LayoutVerbs.Usage, await Run("t1", "mail", "lead", "--kind", "order", "x"));
        Assert.Equal(LayoutVerbs.Usage, await Run("t1", "mail", "lead", "--state", "fine", "x"));
        Assert.Equal(LayoutVerbs.Usage, await Run("t1", "mail", "lead", "  "));

        Assert.Empty(Mail.Messages);
    }

    [Fact]
    public async Task Inbox_is_a_terminals_own()
    {
        Assert.Equal(LayoutVerbs.NotDone, await Run(null, "inbox"));
    }

    [Fact]
    public async Task A_message_may_start_with_dashes_after_a_double_dash()
    {
        Assert.Equal(LayoutVerbs.Done, await Run("t2", "mail", "--kind", "report", "--", "lead", "--force was refused"));

        Assert.Equal("--force was refused", Assert.Single(Mail.Messages).Text);
    }

    [Fact]
    public void The_document_cuts_long_text_drops_expired_messages_and_keeps_the_newest_when_full()
    {
        var now = 10L * 24 * 3600 * 1000;
        var old = new MailMessage { Id = "old", To = "lead", At = now - (long)MailDocument.Lifetime.TotalMilliseconds, Text = "stale" };
        var doc = MailDocument.Empty with { Messages = [old] };

        doc = doc.With(new MailMessage { Id = "long", To = "lead", At = now, Text = new string('x', MailDocument.MaxText + 50) }, now);
        Assert.Equal(["long"], doc.Messages.Select(m => m.Id));
        Assert.Equal(MailDocument.MaxText, doc.Messages[0].Text.Length);

        for (var i = 0; i < MailDocument.MaxMessages; i++)
            doc = doc.With(new MailMessage { Id = $"m{i}", To = "lead", At = now, Text = "t" }, now);
        Assert.Equal(MailDocument.MaxMessages, doc.Messages.Count);
        Assert.Equal("m0", doc.Messages[0].Id);
        Assert.Equal($"m{MailDocument.MaxMessages - 1}", doc.Messages[^1].Id);
    }

    [Fact]
    public void A_newer_builds_fields_are_kept_and_a_message_missing_its_id_is_dropped()
    {
        var value = JsonDocument.Parse("""
            {"v":1,"later":1,"messages":[{"id":"a","to":"lead","at":5,"kind":"report","text":"hi","seen":true},{"to":"lead","text":"no id"}]}
            """).RootElement;

        var doc = MailDocument.Parse(value);

        var kept = Assert.Single(doc.Messages);
        Assert.True(doc.Extra!.ContainsKey("later"));
        Assert.True(kept.Extra!.ContainsKey("seen"));
        Assert.Contains("\"later\"", doc.ToJson().GetRawText());
        Assert.False(MailDocument.Parse(JsonDocument.Parse("""{"v":2}""").RootElement).Writable);
    }
}
