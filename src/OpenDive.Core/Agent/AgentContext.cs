namespace OpenDive.Core.Agent;

/// <summary>
/// Session memory that survives provider switches, barge-ins and many turns.
/// Completed steps and remembered values are never discarded by a new instruction.
/// </summary>
public sealed class AgentContext
{
    private const int MaximumMemoryEntries = 64;
    private const int MaximumMemoryValueLength = 4096;
    private readonly List<AgentUserMessage> _messages = [];
    private readonly List<string> _instructions = [];
    private readonly Dictionary<string, string> _memory = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AgentStepRecord> _steps = [];

    public AgentContext(string originalGoal)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(originalGoal);
        OriginalGoal = originalGoal;
        ActiveGoal = originalGoal;
    }

    public string OriginalGoal { get; }

    public string ActiveGoal { get; private set; }

    public IReadOnlyList<AgentUserMessage> Messages => _messages;

    public IReadOnlyList<string> Instructions => _instructions;

    public IReadOnlyDictionary<string, string> Memory => _memory;

    public IReadOnlyList<AgentStepRecord> Steps => _steps;

    public int TurnCount { get; private set; }

    public void ApplyUserInstruction(string text, AgentMessageSource source)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var trimmed = text.Trim();
        _messages.Add(new AgentUserMessage(trimmed, DateTimeOffset.UtcNow, source));
        _instructions.Add(trimmed);
        ActiveGoal = trimmed;
    }

    public void Remember(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (var (key, value) in values)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                continue;
            }

            _memory[key.Trim()] = value.Length > MaximumMemoryValueLength
                ? value[..MaximumMemoryValueLength]
                : value;

            while (_memory.Count > MaximumMemoryEntries)
            {
                _memory.Remove(_memory.Keys.First());
            }
        }
    }

    public void AddStep(AgentStepRecord step)
    {
        ArgumentNullException.ThrowIfNull(step);
        _steps.Add(step);
    }

    public void IncrementTurn() => TurnCount++;

    public IReadOnlyList<AgentStepRecord> RecentSteps(int maximum = 8) =>
        _steps.Count <= maximum ? _steps : _steps.Skip(_steps.Count - maximum).ToArray();

    public string DescribeInstructions() =>
        _instructions.Count == 0
            ? "(keine weiteren Anweisungen)"
            : string.Join("\n", _instructions.Select((instruction, index) => $"{index + 1}. {instruction}"));
}
