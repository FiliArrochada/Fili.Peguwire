namespace Fili.Peguwire.UnitTests;

/// <summary>
/// Waits up to 15 s for something that happens on another task, then asserts it did. It returns as soon as it
/// happens; the margin is for a busy CI runner, where 5 s was once not enough.
/// </summary>
internal static class Eventually
{
    internal static async Task WaitAsync(Func<bool> done)
    {
        for (var i = 0; i < 300 && !done(); i++)
            await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(done());
    }
}
