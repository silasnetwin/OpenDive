namespace OpenDive.Agent.Decisions;

public sealed class AgentDecisionDto
{
    public string? Summary { get; set; }

    public List<AgentActionDto>? Actions { get; set; }

    public bool Done { get; set; }

    public string? FinalAnswer { get; set; }

    public AgentVerificationDto? Verification { get; set; }

    public Dictionary<string, string>? Memory { get; set; }

    public string? Question { get; set; }
}

public sealed class AgentActionDto
{
    public string? Kind { get; set; }

    public string? TargetId { get; set; }

    public AgentPointDto? Point { get; set; }

    public AgentPointDto? EndPoint { get; set; }

    public string? Button { get; set; }

    public string? Text { get; set; }

    public string? Key { get; set; }

    public int ScrollDelta { get; set; }

    public int DelayMs { get; set; }

    public string? Value { get; set; }

    public string? RiskHint { get; set; }

    public string? Description { get; set; }
}

public sealed class AgentPointDto
{
    public int X { get; set; }

    public int Y { get; set; }
}

public sealed class AgentVerificationDto
{
    public string? Kind { get; set; }

    public string? TargetId { get; set; }

    public string? ExpectedValue { get; set; }

    public string? ExpectedText { get; set; }

    public int? TimeoutMs { get; set; }
}
