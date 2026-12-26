namespace Fili.Peguwire.UnitTests;

/// <summary>Waits up to 5 s for something that happens on another task, then asserts it did.</summary>
internal static class Eventually
{
    internal static async Task WaitAsync(Func<bool> done)
    {
        for (var i = 0; i < 100 && !done(); i++)
            await Task.Delay(50, TestContext.Current.CancellationToken);
        Assert.True(done());
    }
}
