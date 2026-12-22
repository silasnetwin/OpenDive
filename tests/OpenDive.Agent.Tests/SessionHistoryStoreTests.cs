using OpenDive.Core.Sessions;
using OpenDive.Platform.Sessions;

namespace OpenDive.Agent.Tests;

public sealed class SessionHistoryStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(
        Path.GetTempPath(),
        $"OpenDive-history-tests-{Guid.NewGuid():N}");

    public SessionHistoryStoreTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public async Task Add_KeepsNewestFiftyEntries()
    {
        var store = new SessionHistoryStore(_directory);
        for (var index = 1; index <= 55; index++)
        {
            await store.AddAsync(Entry(index));
        }

        var entries = await new SessionHistoryStore(_directory).LoadAsync();

        Assert.Equal(SessionHistoryStore.MaximumEntries, entries.Count);
        Assert.Equal("Aufgabe 55", entries[0].Goal);
        Assert.Equal("Aufgabe 6", entries[^1].Goal);
    }

    [Fact]
    public async Task Clear_DeletesTheFileAndEntries()
    {
        var store = new SessionHistoryStore(_directory);
        await store.AddAsync(Entry(1));

        await store.ClearAsync();

        Assert.Empty(await store.LoadAsync());
        Assert.False(File.Exists(store.FilePath));
    }

    [Fact]
    public async Task CorruptFile_IsBackedUpAndTreatedAsEmpty()
    {
        var store = new SessionHistoryStore(_directory);
        Directory.CreateDirectory(_directory);
        await File.WriteAllTextAsync(store.FilePath, "{ kaputt");

        var entries = await store.LoadAsync();

        Assert.Empty(entries);
        Assert.True(Directory.EnumerateFiles(_directory, "history.json.corrupt-*").Any());
    }

    [Fact]
    public void Summarize_ComputesSuccessRateAndDurations()
    {
        var summary = SessionHistoryStore.Summarize(
        [
            Entry(1, "Completed", TimeSpan.FromSeconds(2)),
            Entry(2, "FastPath", TimeSpan.FromSeconds(4)),
            Entry(3, "Failed", TimeSpan.FromSeconds(6)),
        ]);

        Assert.Equal(3, summary.Count);
        Assert.Equal(2, summary.Succeeded);
        Assert.Equal(2.0 / 3, summary.SuccessRate, 3);
        Assert.Equal(TimeSpan.FromSeconds(4), summary.AverageDuration);
        Assert.Equal(TimeSpan.FromSeconds(12), summary.TotalDuration);
    }

    [Fact]
    public void Summarize_Empty_ReturnsEmpty()
    {
        Assert.Equal(SessionHistorySummary.Empty, SessionHistoryStore.Summarize([]));
    }

    private static SessionHistoryEntry Entry(
        int index,
        string outcome = "Completed",
        TimeSpan? duration = null) =>
        new(
            $"id-{index}",
            DateTimeOffset.UnixEpoch.AddMinutes(index),
            $"Aufgabe {index}",
            "Drive",
            "Ollama · qwen2.5vl:7b",
            "ollama:qwen2.5vl:7b",
            outcome,
            duration ?? TimeSpan.FromSeconds(index),
            Steps: 2,
            Actions: 3,
            EstimatedCostUsd: null,
            "ok");

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, recursive: true);
        }
    }
}
