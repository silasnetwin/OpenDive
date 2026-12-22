using System.Text.Json;
using Microsoft.Extensions.Logging;
using OpenDive.Automation.Safety;
using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Mcp;
using OpenDive.Core.Perception;
using OpenDive.Perception.UiAutomation;

namespace OpenDive.App.Mcp;

/// <summary>
/// Local MCP tools for coding agents. Observation is read-only; every input action
/// requires an explicit per-action confirmation before the normal safety executor
/// runs it.
/// </summary>
public sealed class McpToolHandler : IMcpToolHandler
{
    private readonly IObservationService _observations;
    private readonly IActionExecutor _executor;
    private readonly IConfirmationService _confirmations;
    private readonly ActionRiskClassifier _riskClassifier;
    private readonly ILogger<McpToolHandler> _logger;
    private ScreenObservation? _lastObservation;

    public McpToolHandler(
        IObservationService observations,
        IActionExecutor executor,
        IConfirmationService confirmations,
        ActionRiskClassifier riskClassifier,
        ILogger<McpToolHandler> logger)
    {
        _observations = observations ?? throw new ArgumentNullException(nameof(observations));
        _executor = executor ?? throw new ArgumentNullException(nameof(executor));
        _confirmations = confirmations ?? throw new ArgumentNullException(nameof(confirmations));
        _riskClassifier = riskClassifier ?? throw new ArgumentNullException(nameof(riskClassifier));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public IReadOnlyList<McpToolDefinition> Tools { get; } =
    [
        new(
            "observe",
            "Captures the active window: screenshot plus a UI Automation digest with stable element ids. Call this before targeting an element.",
            """{"type":"object","properties":{},"additionalProperties":false}"""),
        new(
            "click",
            "Clicks a UI element from the last observe call or a screen point. Requires confirmation.",
            """{"type":"object","properties":{"targetId":{"type":"string"},"x":{"type":"integer"},"y":{"type":"integer"},"button":{"type":"string","enum":["Left","Right","Middle"]}},"additionalProperties":false}"""),
        new(
            "type_text",
            "Types text into the focused control or a target element. Requires confirmation.",
            """{"type":"object","properties":{"text":{"type":"string"},"targetId":{"type":"string"}},"required":["text"],"additionalProperties":false}"""),
        new(
            "press_key",
            "Presses a key or chord such as Enter, Escape or Ctrl+S. Requires confirmation.",
            """{"type":"object","properties":{"key":{"type":"string"}},"required":["key"],"additionalProperties":false}"""),
        new(
            "scroll",
            "Scrolls the focused control. Negative delta scrolls down. Requires confirmation.",
            """{"type":"object","properties":{"delta":{"type":"integer"}},"required":["delta"],"additionalProperties":false}"""),
        new(
            "focus_element",
            "Focuses a UI element from the last observe call. Requires confirmation.",
            """{"type":"object","properties":{"targetId":{"type":"string"}},"required":["targetId"],"additionalProperties":false}"""),
        new(
            "invoke_element",
            "Invokes a UI element from the last observe call. Requires confirmation.",
            """{"type":"object","properties":{"targetId":{"type":"string"}},"required":["targetId"],"additionalProperties":false}"""),
        new(
            "set_value",
            "Sets the value of a UI element from the last observe call. Requires confirmation.",
            """{"type":"object","properties":{"targetId":{"type":"string"},"value":{"type":"string"}},"required":["targetId","value"],"additionalProperties":false}"""),
    ];

    public async Task<McpToolResult> CallAsync(
        string name,
        JsonElement arguments,
        CancellationToken cancellationToken = default)
    {
        try
        {
            return name switch
            {
                "observe" => await ObserveAsync(cancellationToken).ConfigureAwait(false),
                "click" => await ClickAsync(arguments, cancellationToken).ConfigureAwait(false),
                "type_text" => await TypeTextAsync(arguments, cancellationToken).ConfigureAwait(false),
                "press_key" => await PressKeyAsync(arguments, cancellationToken).ConfigureAwait(false),
                "scroll" => await ScrollAsync(arguments, cancellationToken).ConfigureAwait(false),
                "focus_element" => await ElementActionAsync(
                    arguments,
                    AutomationActionKind.FocusElement,
                    "Element fokussieren",
                    cancellationToken).ConfigureAwait(false),
                "invoke_element" => await ElementActionAsync(
                    arguments,
                    AutomationActionKind.InvokeElement,
                    "Element auslösen",
                    cancellationToken).ConfigureAwait(false),
                "set_value" => await SetValueAsync(arguments, cancellationToken).ConfigureAwait(false),
                _ => McpToolResult.Text($"Unbekanntes Tool: {name}", isError: true),
            };
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "MCP tool {Tool} failed.", name);
            return McpToolResult.Text($"Fehler: {exception.Message}", isError: true);
        }
    }

    private async Task<McpToolResult> ObserveAsync(CancellationToken cancellationToken)
    {
        var observation = await CaptureAsync(cancellationToken).ConfigureAwait(false);
        _lastObservation = observation;
        var digest = UiTreeTextFormatter.Format(observation.Ui);
        var monitor = observation.Monitors.FirstOrDefault();
        if (monitor is null)
        {
            return McpToolResult.Text(digest);
        }

        return McpToolResult.Image(
            monitor.Image.MediaType,
            monitor.Image.Data,
            digest);
    }

    private async Task<McpToolResult> ClickAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var target = ResolveTarget(GetString(arguments, "targetId"));
        var point = target is null
            ? new ScreenPoint(GetInt(arguments, "x") ?? 0, GetInt(arguments, "y") ?? 0)
            : (ScreenPoint?)null;
        if (target is null && point is null)
        {
            return McpToolResult.Text("click braucht targetId oder x/y.", isError: true);
        }

        var button = Enum.TryParse<PointerButton>(GetString(arguments, "button"), ignoreCase: true, out var parsed)
            ? parsed
            : PointerButton.Left;
        var action = target is not null
            ? AutomationAction.Click(target, button)
            : AutomationAction.Click(point!.Value, button);
        return await ExecuteAsync(
            "MCP: Klick",
            target is null ? $"Klick auf {point}" : "Klick auf UI-Element",
            action,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<McpToolResult> TypeTextAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var text = GetString(arguments, "text");
        if (string.IsNullOrEmpty(text))
        {
            return McpToolResult.Text("type_text braucht text.", isError: true);
        }

        var target = ResolveTarget(GetString(arguments, "targetId"));
        return await ExecuteAsync(
            "MCP: Text eingeben",
            target is null ? "Text in das fokussierte Feld eingeben" : "Text in das Ziel-Element eingeben",
            AutomationAction.Type(text),
            cancellationToken,
            focusTarget: target).ConfigureAwait(false);
    }

    private async Task<McpToolResult> PressKeyAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var key = GetString(arguments, "key");
        if (string.IsNullOrWhiteSpace(key))
        {
            return McpToolResult.Text("press_key braucht key.", isError: true);
        }

        return await ExecuteAsync(
            "MCP: Taste drücken",
            $"Tastenkombination {key}",
            AutomationAction.PressKey(key),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<McpToolResult> ScrollAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var delta = GetInt(arguments, "delta");
        if (delta is null or 0)
        {
            return McpToolResult.Text("scroll braucht ein delta != 0.", isError: true);
        }

        return await ExecuteAsync(
            "MCP: Scrollen",
            $"Scrollen um {delta}",
            new AutomationAction { Kind = AutomationActionKind.Scroll, ScrollDelta = delta!.Value },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<McpToolResult> ElementActionAsync(
        JsonElement arguments,
        AutomationActionKind kind,
        string description,
        CancellationToken cancellationToken)
    {
        var target = ResolveTarget(GetString(arguments, "targetId"));
        if (target is null)
        {
            return McpToolResult.Text("Dieses Tool braucht eine targetId aus dem letzten observe.", isError: true);
        }

        return await ExecuteAsync(
            $"MCP: {description}",
            description,
            new AutomationAction { Kind = kind, Target = target },
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<McpToolResult> SetValueAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var target = ResolveTarget(GetString(arguments, "targetId"));
        var value = GetString(arguments, "value");
        if (target is null || value is null)
        {
            return McpToolResult.Text("set_value braucht targetId und value.", isError: true);
        }

        return await ExecuteAsync(
            "MCP: Wert setzen",
            "Wert in UI-Element schreiben",
            AutomationAction.SetValue(target, value),
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<McpToolResult> ExecuteAsync(
        string title,
        string summary,
        AutomationAction action,
        CancellationToken cancellationToken,
        TrackedTarget? focusTarget = null)
    {
        var observation = await CaptureAsync(cancellationToken).ConfigureAwait(false);
        var steps = new List<ActionStep>();
        if (focusTarget is not null)
        {
            steps.Add(new ActionStep(
                "focus",
                new AutomationAction { Kind = AutomationActionKind.FocusElement, Target = focusTarget },
                "Ziel fokussieren",
                ActionRisk.Low));
        }

        steps.Add(new ActionStep("mcp", action, summary, _riskClassifier.Classify(
            new ActionStep("mcp", action, summary),
            target: null)));
        var confirmation = await _confirmations.ConfirmAsync(
            new ConfirmationRequest(
                title,
                summary,
                $"MCP-Client fordert eine Aktion an.\n\n{Describe(action)}\n\nZiel-Fenster: {observation.Ui.WindowTitle ?? observation.Ui.ProcessName}",
                steps.Max(step => step.RiskHint),
                observation.Ui.WindowTitle,
                TimeSpan.FromSeconds(30)),
            cancellationToken).ConfigureAwait(false);
        if (!confirmation.IsApproved)
        {
            return McpToolResult.Text(
                $"Aktion nicht bestätigt ({confirmation.Decision}).",
                isError: true);
        }

        var sequence = new ActionSequence(
            Guid.NewGuid().ToString("N"),
            summary,
            CompanionMode.Drive,
            steps,
            observation.Ui.RootWindowHandle);
        var result = await _executor.ExecuteAsync(
            sequence,
            new ActionExecutionContext { Speed = InputSpeedProfile.Balanced },
            cancellationToken).ConfigureAwait(false);
        return result.Status is ActionSequenceStatus.Completed or ActionSequenceStatus.Simulated
            ? McpToolResult.Text($"Aktion ausgeführt: {result.Message}")
            : McpToolResult.Text($"Aktion fehlgeschlagen ({result.Status}): {result.Message}", isError: true);
    }

    private Task<ScreenObservation> CaptureAsync(CancellationToken cancellationToken) =>
        _observations.CaptureAsync(
            new ObservationOptions
            {
                IncludeAllMonitors = false,
                MaxImageDimension = 1280,
                ImageFormat = ObservationImageFormat.Jpeg,
                JpegQuality = 80,
                Ui = new UiCaptureOptions
                {
                    MaxNodes = 700,
                    MaxDepth = 24,
                    Timeout = TimeSpan.FromSeconds(2),
                },
            },
            cancellationToken);

    private TrackedTarget? ResolveTarget(string? targetId)
    {
        if (string.IsNullOrWhiteSpace(targetId))
        {
            return null;
        }

        var observation = _lastObservation
            ?? throw new InvalidOperationException("Zuerst observe aufrufen, um Element-IDs zu erhalten.");
        var element = observation.Ui.Elements.FirstOrDefault(
            candidate => string.Equals(candidate.Id, targetId.Trim(), StringComparison.Ordinal))
            ?? throw new InvalidOperationException($"Unbekannte Element-ID '{targetId}'. Erneut observe aufrufen.");
        return TrackedTarget.FromElement(element);
    }

    private static string Describe(AutomationAction action) =>
        $"{action.Kind}"
        + (action.Target is { } target ? $" · {target.ControlType} '{(target.Name ?? target.AutomationId)}'" : string.Empty)
        + (action.Point is { } point ? $" @ {point.X},{point.Y}" : string.Empty)
        + (action.Text is { Length: > 0 } text ? $" · Text: {Shorten(text)}" : string.Empty)
        + (action.Key is { } key ? $" · {key}" : string.Empty)
        + (action.Value is { } value ? $" · Wert: {Shorten(value)}" : string.Empty);

    private static string Shorten(string value) =>
        value.Length <= 80 ? value : value[..80] + "…";

    private static string? GetString(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object
        && arguments.TryGetProperty(name, out var element)
        && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;

    private static int? GetInt(JsonElement arguments, string name) =>
        arguments.ValueKind == JsonValueKind.Object
        && arguments.TryGetProperty(name, out var element)
        && element.TryGetInt32(out var value)
            ? value
            : null;
}
