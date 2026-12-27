namespace Fili.Peguwire.UnitTests.Agents;

/// <summary>
/// Each agent's resume takes only the exact id shape it makes (design 32 §3): an id goes onto a command line,
/// so one character more or less, another case or a line break after it is not a session.
/// </summary>
public class SessionIdsTests
{
    const string Guid = "01a26669-d6a5-7070-bd83-facd9ebfc1ee";
    static readonly string Hex64 = new('a', 64);

    [Theory]
    // A dashed GUID, nothing else Guid.TryParse takes.
    [InlineData("droid", Guid, true)]
    [InlineData("qwen", "01a26669d6a57070bd83facd9ebfc1ee", false)]
    [InlineData("pi", "{01a26669-d6a5-7070-bd83-facd9ebfc1ee}", false)]
    [InlineData("cursor", " 01a26669-d6a5-7070-bd83-facd9ebfc1ee", false)]
    // Kimi: session_ and a dashed GUID.
    [InlineData("kimi", "session_" + Guid, true)]
    [InlineData("kimi", "Session_" + Guid, false)]
    [InlineData("kimi", "session_01a26669d6a57070bd83facd9ebfc1ee", false)]
    [InlineData("kimi", Guid, false)]
    // Kiro: sess_ and a dashed GUID.
    [InlineData("kiro", "sess_" + Guid, true)]
    [InlineData("kiro", "session_" + Guid, false)]
    [InlineData("kiro", "Sess_" + Guid, false)]
    [InlineData("kiro", "sess_{01a26669-d6a5-7070-bd83-facd9ebfc1ee}", false)]
    // OpenCode and Kilo: ses_, 12 hex digits, 14 letters or digits.
    [InlineData("kilo", "ses_d998f5b90ffeo8iBDB4I7xuYKV", true)]
    [InlineData("kilo", "ses_d998f5b90ffeo8iBDB4I7xuYK", false)]
    [InlineData("kilo", "ses_d998f5b90ffeo8iBDB4I7xuYKVW", false)]
    [InlineData("kilo", "xses_d998f5b90ffeo8iBDB4I7xuYKV", false)]
    [InlineData("kilo", "ses_d998f5b90ffeo8iBDB4I7xuYKV\n", false)]
    [InlineData("kilo", "ses_d998f5b90ffeo8iBDB4I7xu-KV", false)]
    // Junie: session-, yyMMdd-HHmmss and four lower-case letters or digits.
    [InlineData("junie", "session-261212-120158-xlye", true)]
    [InlineData("junie", "session-261212-120158-x1y9", true)]
    [InlineData("junie", "session-261212-120158-XLYE", false)]
    [InlineData("junie", "session-26121-120158-xlye", false)]
    [InlineData("junie", "session-261212-12015-xlye", false)]
    [InlineData("junie", "session-261212-120158-xly", false)]
    [InlineData("junie", "session-261212-120158-xlyes", false)]
    [InlineData("junie", "xsession-261212-120158-xlye", false)]
    [InlineData("junie", "session-261212-120158-xlye\n", false)]
    // Goose: the day and a count of one to six digits.
    [InlineData("goose", "20261212_5", true)]
    [InlineData("goose", "20261212_123456", true)]
    [InlineData("goose", "20261212_1234567", false)]
    [InlineData("goose", "20261212_", false)]
    [InlineData("goose", "2026121_5", false)]
    [InlineData("goose", "202612125_5", false)]
    [InlineData("goose", "x20261212_5", false)]
    [InlineData("goose", "20261212_5\n", false)]
    // Cline: 13 digits of milliseconds and five lower-case letters or digits.
    [InlineData("cline", "1765540918123_ab1c2", true)]
    [InlineData("cline", "1765540918123_AB1C2", false)]
    [InlineData("cline", "176554091812_ab1c2", false)]
    [InlineData("cline", "17655409181234_ab1c2", false)]
    [InlineData("cline", "1765540918123_ab1c", false)]
    [InlineData("cline", "1765540918123_ab1c23", false)]
    [InlineData("cline", "1765540918123_ab1c2\n", false)]
    [InlineData("cline", "conv_1765540918123", false)]
    // Reasonix: date, time, nanoseconds, then its model; never a planner's or subagent's id.
    [InlineData("reasonix", "20261212-150158.1-m", true)]
    [InlineData("reasonix", "20261212-150158.123456789-gpt_5+x", true)]
    [InlineData("reasonix", "20261212-150158.1234567890-m", false)]
    [InlineData("reasonix", "20261212-150158.-m", false)]
    [InlineData("reasonix", "20261212-150158-m", false)]
    [InlineData("reasonix", "2026121-150158.1-m", false)]
    [InlineData("reasonix", "20261212-15015.1-m", false)]
    [InlineData("reasonix", "20261212-150158.1--m", false)]
    [InlineData("reasonix", "20261212-150158.1-", false)]
    [InlineData("reasonix", "x20261212-150158.1-m", false)]
    [InlineData("reasonix", "20261212-150158.1-m\n", false)]
    [InlineData("reasonix", "20261212-150158.1-m m", false)]
    // Antigravity: a GUID in lower case only.
    [InlineData("antigravity", Guid, true)]
    [InlineData("antigravity", "01A26669-D6A5-7070-BD83-FACD9EBFC1EE", false)]
    [InlineData("antigravity", "01A26669-d6a5-7070-bd83-facd9ebfc1ee", false)]
    [InlineData("antigravity", "01a26669d6a57070bd83facd9ebfc1ee", false)]
    [InlineData("antigravity", "x01a26669-d6a5-7070-bd83-facd9ebfc1ee", false)]
    [InlineData("antigravity", Guid + "\n", false)]
    [InlineData("antigravity", "01a26669-d6a5-7070-bd83-facd9ebfc1e", false)]
    // An agent with no resume by id, or none at all.
    [InlineData("aider", Guid, false)]
    [InlineData("nobody", Guid, false)]
    public void Each_agent_resumes_only_the_exact_shape_it_makes(string agent, string id, bool resumable) =>
        Assert.Equal(resumable, SessionIds.Resumable(agent, id));

    [Fact]
    public void Hermes_resumes_local_and_64_lower_case_hex_digits_only()
    {
        Assert.True(SessionIds.Resumable("hermes", "local-" + Hex64));
        Assert.True(SessionIds.Resumable("hermes", "local-" + new string('0', 32) + new string('f', 32)));
        Assert.False(SessionIds.Resumable("hermes", "local-" + Hex64[1..]));
        Assert.False(SessionIds.Resumable("hermes", "local-" + Hex64 + "a"));
        Assert.False(SessionIds.Resumable("hermes", "local-" + Hex64.ToUpperInvariant()));
        Assert.False(SessionIds.Resumable("hermes", "local-" + new string('g', 64)));
        Assert.False(SessionIds.Resumable("hermes", "remote-" + Hex64));
        Assert.False(SessionIds.Resumable("hermes", "xlocal-" + Hex64));
        Assert.False(SessionIds.Resumable("hermes", "local-" + Hex64 + "\n"));
    }

    [Fact]
    public void A_reasonix_model_is_at_most_96_characters()
    {
        Assert.True(SessionIds.Resumable("reasonix", "20261212-150158.1-" + new string('m', 96)));
        Assert.False(SessionIds.Resumable("reasonix", "20261212-150158.1-" + new string('m', 97)));
    }
}
