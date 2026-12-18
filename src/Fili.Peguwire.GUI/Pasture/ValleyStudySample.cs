namespace Fili.Peguwire.Pasture;

internal static class ValleyStudySample
{
    public const string Question = "Should I retain backwards compatibility with the v1 API?";
    public const string Command = "npm run test:integration";
    public const string Permission = "Permission requested: " + Command;

    public const string Conversation = """
        Developer — Keep the original item response usable by existing v1 clients. Add opt-in v2 responses and run the integration suite if you need it.

        Agent — The unit checks passed. The first integration run showed that an unversioned request received the v2 body, so I changed the fallback and added coverage for explicitly requested versions.

        Agent — I am asking before rerunning the integration suite because it needs a loopback listener and a temporary database.
        """;

    public const string Request = """
        I need to run the integration suite against the API compatibility changes before I can say whether the branch is safe to hand off. The unit tests cover the request parser and the serializer in isolation, but they do not exercise the HTTP adapter, the database lookup, or the version negotiation middleware together. The change is supposed to preserve the v1 shape for existing clients while allowing the v2 shape when the caller explicitly opts in. A passing type check cannot establish that the deployed route still distinguishes those cases.

        I will run the command from the current checkout, not from the parent directory. The npm script uses the dependency tree already installed in this checkout; it does not install or update packages. It starts a loopback HTTP listener on an ephemeral port and creates a new temporary SQLite database for each worker. Test credentials are generated locally and discarded. The suite is configured not to contact the public API or use a shared database. The expected writes are the temporary database, its journal, and the integration report under the project's ignored output directory.

        The last run failed while checking the legacy list endpoint. The fixture sent a request without a version header and the middleware fell through to the new default. The handler returned a v2 object with a results member instead of the v1 top-level array, so the consumer assertion failed before it reached the pagination checks. A runner retry produced the same result. I changed the fallback so an absent header resolves to v1; explicitly unknown versions are still rejected rather than silently downgraded.

        The affected files listed below cover the middleware, response formatting, routes, and integration fixtures. The npm script itself is unchanged. Review the diff particularly around the fallback and the fixture's cleanup. The new tests pair an unversioned request with an explicitly versioned one, so a change that accidentally forces every response to v1 should also fail. The test harness tears down the listener and deletes the temporary database in a finally block, including when an assertion fails. The previous output below is from the isolated test checkout, not from production.

        If you approve, I will run only this integration target once and report the exit code and the first failing assertion, if any. I will not retry automatically, run a deployment, reset the checkout, change dependencies, or upload the report. If the test succeeds, I will leave the changes in the working tree for review. If it fails, I will keep the report and ask before doing anything outside the existing task. If you reject, I will leave the branch as it is and note that compatibility is not verified end to end.

        The key decision is whether the temporary local listener and database writes are acceptable in this sandbox. No production data, customer credentials, or externally reachable endpoints are required. An environment where loopback binding or temporary directory writes are prohibited should reject the request rather than widen permissions. If that is the case, I can still report the unit test results and the specific behaviors that remain unverified: version negotiation for existing clients, serialization of the legacy array, pagination headers, and cleanup when the handler exits early.
        """;

    public const string Log = """
        [integration] GET /api/items without Accept-Version
        [negotiation] default=2, selected=2
        AssertionError: expected v1 response to be an array, received object
        Expected: [ { "id": "example-1", "name": "Example" } ]
        Received: { "results": [ { "id": "example-1", "name": "Example", "updatedAt": null } ], "next": null }
        [integration] 1 failed, 17 passed; exit code 1
        [cleanup] listener stopped; temporary database removed
        """;

    static readonly (string Path, string Clause)[] Changes =
    [
        ("src/http/resolve-version.ts", "resolveVersion"),
        ("src/http/serialize-items.ts", "serializeItems"),
        ("src/routes/list-items.ts", "listItems"),
        ("test/integration/version-negotiation.test.ts", "expectVersion"),
        ("test/integration/legacy-pagination.test.ts", "expectPage"),
        ("test/integration/fixtures/client.ts", "makeClient"),
        ("test/integration/fixtures/database.ts", "makeDatabase"),
        ("test/integration/fixtures/server.ts", "startServer"),
    ];

    public static IReadOnlyList<string> Files { get; } = [.. Changes.Select(c => c.Path)];

    public static string Diff { get; } = string.Join('\n', Changes.Select(c =>
        $"diff --git a/{c.Path} b/{c.Path}\n--- a/{c.Path}\n+++ b/{c.Path}\n@@ -10,12 +10,12 @@\n" +
        string.Join('\n', Enumerable.Range(1, 12).Select(i =>
            $"-const case{i} = {c.Clause}(fixtures[{i - 1}], {{ defaultVersion: '2', preserveLegacyResponse: false }});\n" +
            $"+const case{i} = {c.Clause}(fixtures[{i - 1}], {{ defaultVersion: '1', preserveLegacyResponse: true, rejectUnknownExplicitVersions: true }});"))));
}
