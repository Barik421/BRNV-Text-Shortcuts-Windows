using System.IO.Pipes;
using Brnv.Desktop;
using Xunit;

namespace Brnv.Tests;

public sealed class InstanceActivationTests
{
    [Fact] public async Task RepeatedLaunchRequestsActivateExistingInstance()
    {
        var name = "brnv-test-" + Guid.NewGuid().ToString("N"); var calls = 0;
        using var listener = new InstanceActivation(name, () => Interlocked.Increment(ref calls));
        try
        {
            for (var i = 0; i < 3; i++)
                Assert.True(await InstanceActivation.RequestAsync(name, pid => Assert.Equal(Environment.ProcessId, pid)));
            Assert.Equal(3, calls);
        }
        finally { listener.Dispose(); await listener.Completion.WaitAsync(TimeSpan.FromSeconds(5)); }
    }
    [Fact] public async Task DisconnectedOrInvalidClientDoesNotPreventNextActivation()
    {
        var name = "brnv-test-" + Guid.NewGuid().ToString("N"); var calls = 0;
        using var listener = new InstanceActivation(name, () => Interlocked.Increment(ref calls));
        try
        {
            using (var client = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly))
            {
                await client.ConnectAsync(2000); var pid = new byte[4]; await client.ReadExactlyAsync(pid);
                await client.WriteAsync(new byte[] { 99 }); var ack = new byte[1]; await client.ReadExactlyAsync(ack);
            }
            Assert.Equal(0, calls);
            Assert.True(await InstanceActivation.RequestAsync(name)); Assert.Equal(1, calls);
        }
        finally { listener.Dispose(); await listener.Completion.WaitAsync(TimeSpan.FromSeconds(5)); }
    }
    [Fact] public async Task MissingInstanceTimesOutWithoutClaimingSuccess()
    {
        Assert.False(await InstanceActivation.RequestAsync("brnv-missing-" + Guid.NewGuid().ToString("N")));
    }
}
