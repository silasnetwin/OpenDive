using OpenDive.Automation.Execution;

namespace OpenDive.Automation.Tests;

public sealed class ExecutionControllerTests
{
    [Fact]
    public async Task Pause_BlocksUntilResume()
    {
        using var controller = new ExecutionController();
        controller.Pause("user input");
        var wait = controller.WaitWhilePausedAsync();

        Assert.True(controller.IsPaused);
        Assert.False(wait.IsCompleted);

        controller.Resume();
        await wait;
        Assert.False(controller.IsPaused);
    }

    [Fact]
    public async Task EmergencyStop_CancelsPausedWait()
    {
        using var controller = new ExecutionController();
        controller.Pause("user input");
        var wait = controller.WaitWhilePausedAsync();

        controller.EmergencyStop("double escape");

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => wait);
        Assert.True(controller.EmergencyToken.IsCancellationRequested);
        Assert.Equal("double escape", controller.EmergencyReason);
    }

    [Fact]
    public void Events_AreRaised()
    {
        using var controller = new ExecutionController();
        var paused = 0;
        var resumed = 0;
        var stopped = 0;
        controller.Paused += (_, _) => paused++;
        controller.Resumed += (_, _) => resumed++;
        controller.EmergencyStopRequested += (_, _) => stopped++;

        controller.Pause("test");
        controller.Resume();
        controller.EmergencyStop("stop");

        Assert.Equal(1, paused);
        Assert.Equal(1, resumed);
        Assert.Equal(1, stopped);
    }

    [Fact]
    public void Resume_IsIgnoredAfterEmergencyStop()
    {
        using var controller = new ExecutionController();
        controller.Pause("test");
        controller.EmergencyStop("stop");
        controller.Resume();

        Assert.False(controller.IsPaused);
    }

    [Fact]
    public async Task Reset_StartsAFreshEmergencyScope()
    {
        using var controller = new ExecutionController();
        controller.EmergencyStop("stop");
        Assert.True(controller.EmergencyToken.IsCancellationRequested);

        controller.Reset();

        Assert.False(controller.EmergencyToken.IsCancellationRequested);
        controller.Pause("new session");
        var wait = controller.WaitWhilePausedAsync();
        controller.Resume();
        await wait;
    }
}
