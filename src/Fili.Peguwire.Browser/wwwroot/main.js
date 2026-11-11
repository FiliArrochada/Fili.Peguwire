import { dotnet } from './_framework/dotnet.js';

const runtime = await dotnet
    .withDiagnosticTracing(false)
    .withApplicationArgumentsFromQuery()
    .create();

// The splash goes once managed code runs, not when the page loads: the runtime is the slow part.
const loading = document.getElementById('loading');
if (loading) loading.classList.add('done');

const config = runtime.getConfig();
await runtime.runMain(config.mainAssemblyName, [globalThis.location.href]);
