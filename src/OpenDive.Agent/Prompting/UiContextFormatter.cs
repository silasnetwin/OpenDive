using System.Text;
using OpenDive.Core.Perception;

namespace OpenDive.Agent.Prompting;

public sealed record UiContextOptions
{
    public int MaxElements { get; init; } = 160;

    public int MaxNameLength { get; init; } = 120;

    public int MaxValueLength { get; init; } = 160;

    public int MaxCharacters { get; init; } = 24000;
}

/// <summary>
/// Compact, stable UIA representation for the model. Password values are already
/// absent from the snapshot and are additionally marked as &lt;password&gt;.
/// </summary>
public sealed class UiContextFormatter
{
    public string Format(UiTreeSnapshot tree, UiContextOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(tree);
        options ??= new UiContextOptions();
        var builder = new StringBuilder();
        builder.Append("Window: ");
        builder.AppendLine(tree.WindowTitle ?? "<none>");
        builder.Append("Process: ");
        builder.Append(tree.ProcessName ?? "?");
        builder.Append(" (pid ");
        builder.Append(tree.ProcessId);
        builder.AppendLine(")");
        builder.Append("Root HWND: 0x");
        builder.AppendLine(tree.RootWindowHandle.ToString("X"));
        if (tree.Truncated || tree.TimedOut || tree.HadErrors)
        {
            builder.Append("Flags:");
            if (tree.Truncated)
            {
                builder.Append(" truncated");
            }

            if (tree.TimedOut)
            {
                builder.Append(" timed-out");
            }

            if (tree.HadErrors)
            {
                builder.Append(" partial-errors");
            }

            builder.AppendLine();
        }

        builder.AppendLine("Elements (id | control | name | automationId | bounds | patterns | value):");
        if (tree.Elements.Count == 0)
        {
            builder.AppendLine("(none)");
            return builder.ToString();
        }

        var shown = 0;
        foreach (var element in tree.Elements)
        {
            if (shown >= options.MaxElements || builder.Length >= options.MaxCharacters)
            {
                builder.AppendLine("... (truncated for model context)");
                break;
            }

            shown++;
            builder.Append(' ', Math.Min(element.Depth, 16) * 2);
            builder.Append(element.Id);
            builder.Append(" | ");
            builder.Append(element.ControlType);

            if (!string.IsNullOrWhiteSpace(element.Name))
            {
                builder.Append(" | \"");
                builder.Append(Clean(element.Name, options.MaxNameLength));
                builder.Append('"');
            }

            if (!string.IsNullOrWhiteSpace(element.AutomationId))
            {
                builder.Append(" | #");
                builder.Append(Clean(element.AutomationId, options.MaxNameLength));
            }

            builder.Append(" | ");
            builder.Append(element.Bounds.X);
            builder.Append(',');
            builder.Append(element.Bounds.Y);
            builder.Append(' ');
            builder.Append(element.Bounds.Width);
            builder.Append('x');
            builder.Append(element.Bounds.Height);

            if (element.SupportedPatterns.Count > 0)
            {
                builder.Append(" | ");
                builder.Append(string.Join(',', element.SupportedPatterns.Take(10)));
            }

            if (element.IsPassword)
            {
                builder.Append(" | <password>");
            }
            else if (!string.IsNullOrWhiteSpace(element.Value))
            {
                builder.Append(" | value=\"");
                builder.Append(Clean(element.Value, options.MaxValueLength));
                builder.Append('"');
            }

            if (!element.IsEnabled)
            {
                builder.Append(" | disabled");
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static string Clean(string value, int maximum) =>
        (value.Length <= maximum ? value : value[..maximum] + "…")
        .Replace("\r", " ", StringComparison.Ordinal)
        .Replace("\n", " ", StringComparison.Ordinal)
        .Trim();
}
