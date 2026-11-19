import { dotnet } from './_framework/dotnet.js';

const runtime = await dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery()
    .create();

// The splash goes once managed code runs, not when the page loads: the runtime is the slow part.
const loading = document.getElementById('loading');
if (loading) loading.classList.add('done');

const config = runtime.getConfig();
// The browser's language goes in too: the runtime does not make it the page's culture,
// so "Same as the system" would otherwise always be English.
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href, globalThis.navigator.language ?? '']);
