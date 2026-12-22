using System.Text.Json;
using OpenDive.Core.Agent;
using OpenDive.Core.Automation;
using OpenDive.Core.Display;
using OpenDive.Core.Perception;

namespace OpenDive.Agent.Decisions;

public sealed class AgentDecisionException : Exception
{
    public AgentDecisionException(string message)
        : base(message)
    {
    }

    public AgentDecisionException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Parses the model's structured JSON into validated domain actions. Target ids are
/// resolved against the observation that was sent to the model; unknown ids fail hard.
/// </summary>
public sealed class AgentDecisionParser
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Converters = { new LenientStringConverter() },
    };

    public AgentDecision Parse(string text, UiTreeSnapshot uiTree)
    {
        ArgumentNullException.ThrowIfNull(uiTree);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new AgentDecisionException("The model returned an empty decision.");
        }

        AgentDecisionDto? dto;
        try
        {
            dto = JsonSerializer.Deserialize<AgentDecisionDto>(ExtractJson(text), JsonOptions);
        }
        catch (JsonException exception)
        {
            throw new AgentDecisionException($"The model returned invalid JSON: {exception.Message}", exception);
        }

        if (dto is null)
        {
            throw new AgentDecisionException("The model returned an empty JSON object.");
        }

        try
        {
            var elements = uiTree.Elements.ToDictionary(element => element.Id, StringComparer.Ordinal);
            var actions = (dto.Actions ?? [])
                .Select(action => ParseAction(action, elements))
                .ToArray();
            var verification = dto.Verification is null
                ? null
                : ParseVerification(dto.Verification, elements);
            var decision = new AgentDecision(
                string.IsNullOrWhiteSpace(dto.Summary) ? "Schritt" : dto.Summary.Trim(),
                actions,
                dto.Done,
                dto.FinalAnswer,
                verification,
                dto.Memory is null
                    ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    : new Dictionary<string, string>(dto.Memory, StringComparer.OrdinalIgnoreCase),
                string.IsNullOrWhiteSpace(dto.Question) ? null : dto.Question.Trim());
            decision.Validate();
            return decision;
        }
        catch (AgentDecisionException)
        {
            throw;
        }
        catch (ArgumentException exception)
        {
            throw new AgentDecisionException(exception.Message, exception);
        }
    }

    private static PlannedAction ParseAction(
        AgentActionDto dto,
        IReadOnlyDictionary<string, UiElementSnapshot> elements)
    {
        if (string.IsNullOrWhiteSpace(dto.Kind))
        {
            throw new AgentDecisionException("An action is missing its kind.");
        }

        var kind = ParseActionKind(dto.Kind);
        var targetElement = ResolveTarget(dto.TargetId, elements);
        var target = targetElement is null ? null : TrackedTarget.FromElement(targetElement);
        var point = ToScreenPoint(dto.Point);
        var endPoint = ToScreenPoint(dto.EndPoint);
        var action = new AutomationAction
        {
            Kind = kind,
            Point = point,
            EndPoint = endPoint,
            Button = ParseButton(dto.Button),
            Text = dto.Text,
            Key = dto.Key,
            ScrollDelta = dto.ScrollDelta,
            DelayMilliseconds = dto.DelayMs,
            Target = target,
            Value = dto.Value,
        };
        action.Validate();
        var description = string.IsNullOrWhiteSpace(dto.Description)
            ? Describe(kind, targetElement, point)
            : dto.Description.Trim();
        return new PlannedAction(
            action,
            description,
            ParseRisk(dto.RiskHint),
            dto.TargetId);
    }

    private static AgentVerificationSpec? ParseVerification(
        AgentVerificationDto dto,
        IReadOnlyDictionary<string, UiElementSnapshot> elements)
    {
        var kind = ParseVerificationKind(dto.Kind);
        if (kind == VerificationKind.None
            && string.IsNullOrWhiteSpace(dto.TargetId)
            && string.IsNullOrWhiteSpace(dto.ExpectedValue)
            && string.IsNullOrWhiteSpace(dto.ExpectedText))
        {
            // Models often emit {"kind":"None"} instead of omitting the object.
            return null;
        }

        var targetElement = ResolveTarget(dto.TargetId, elements);
        return new AgentVerificationSpec(
            kind,
            targetElement is null ? null : TrackedTarget.FromElement(targetElement),
            dto.ExpectedValue,
            dto.ExpectedText,
            TimeSpan.FromMilliseconds(Math.Clamp(dto.TimeoutMs ?? 2000, 100, 30000)),
            dto.TargetId);
    }

    private static UiElementSnapshot? ResolveTarget(
        string? targetId,
        IReadOnlyDictionary<string, UiElementSnapshot> elements)
    {
        if (string.IsNullOrWhiteSpace(targetId))
        {
            return null;
        }

        if (!elements.TryGetValue(targetId.Trim(), out var element))
        {
            throw new AgentDecisionException(
                $"Target id '{targetId}' is not part of the current observation.");
        }

        return element;
    }

    private static AutomationActionKind ParseActionKind(string value) =>
        Normalize(value) switch
        {
            "move" or "movepointer" or "movemouse" => AutomationActionKind.MovePointer,
            "click" => AutomationActionKind.Click,
            "doubleclick" or "dblclick" => AutomationActionKind.DoubleClick,
            "drag" or "dragdrop" => AutomationActionKind.Drag,
            "type" or "typetext" or "write" or "input" => AutomationActionKind.TypeText,
            "key" or "presskey" or "hotkey" or "shortcut" => AutomationActionKind.PressKey,
            "scroll" or "wheel" => AutomationActionKind.Scroll,
            "focus" or "focuselement" => AutomationActionKind.FocusElement,
            "invoke" or "invokeelement" => AutomationActionKind.InvokeElement,
            "setvalue" or "value" => AutomationActionKind.SetValue,
            "toggle" or "toggleelement" => AutomationActionKind.ToggleElement,
            "select" or "selectelement" => AutomationActionKind.SelectElement,
            "wait" or "sleep" => AutomationActionKind.Wait,
            _ => throw new AgentDecisionException($"Unknown action kind '{value}'."),
        };

    private static VerificationKind ParseVerificationKind(string? value) =>
        Normalize(value ?? "none") switch
        {
            "none" => VerificationKind.None,
            "uitreechanged" or "uichanged" => VerificationKind.UiTreeChanged,
            "foregroundwindowchanged" or "windowchanged" => VerificationKind.ForegroundWindowChanged,
            "elementvalue" or "value" => VerificationKind.ElementValue,
            "textappears" or "textpresent" => VerificationKind.TextAppears,
            "visualchanged" or "screendiff" => VerificationKind.VisualChanged,
            "actionsequencechanged" => VerificationKind.ActionSequenceChanged,
            _ => throw new AgentDecisionException($"Unknown verification kind '{value}'."),
        };

    private static PointerButton ParseButton(string? value) =>
        Normalize(value ?? "left") switch
        {
            "right" => PointerButton.Right,
            "middle" => PointerButton.Middle,
            _ => PointerButton.Left,
        };

    private static ActionRisk ParseRisk(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ActionRisk.Medium;
        }

        return Enum.TryParse<ActionRisk>(value, ignoreCase: true, out var risk)
            ? risk
            : ActionRisk.Medium;
    }

    private static ScreenPoint? ToScreenPoint(AgentPointDto? point) =>
        point is null ? null : new ScreenPoint(point.X, point.Y);

    private static string Describe(
        AutomationActionKind kind,
        UiElementSnapshot? target,
        ScreenPoint? point) =>
        target is not null
            ? $"{kind}: {target.ControlType} '{target.Name}'"
            : point is { } screenPoint
                ? $"{kind} at {screenPoint.X},{screenPoint.Y}"
                : kind.ToString();

    private static string Normalize(string value) =>
        new(value
            .Trim()
            .ToLowerInvariant()
            .Where(character => character is not ' ' and not '_' and not '-')
            .ToArray());

    private static string ExtractJson(string text)
    {
        var trimmed = text.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            var firstLine = trimmed.IndexOf('\n');
            if (firstLine >= 0)
            {
                trimmed = trimmed[(firstLine + 1)..];
            }

            var fence = trimmed.LastIndexOf("```", StringComparison.Ordinal);
            if (fence >= 0)
            {
                trimmed = trimmed[..fence];
            }
        }

        var start = trimmed.IndexOf('{');
        var end = trimmed.LastIndexOf('}');
        return start >= 0 && end > start ? trimmed[start..(end + 1)] : trimmed;
    }
}
