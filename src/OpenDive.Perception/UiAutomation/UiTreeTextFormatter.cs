using System.Text;
using OpenDive.Core.Perception;

namespace OpenDive.Perception.UiAutomation;

/// <summary>
/// Human-readable UIA dump for diagnostics. Password values are never printed.
/// </summary>
public static class UiTreeTextFormatter
{
    public static string Format(UiTreeSnapshot tree)
    {
        ArgumentNullException.ThrowIfNull(tree);
        var builder = new StringBuilder();
        builder.Append("UI tree: ");
        builder.Append(tree.WindowTitle ?? "<no foreground window>");
        builder.Append(" | pid=");
        builder.Append(tree.ProcessId);
        builder.Append(" | process=");
        builder.Append(tree.ProcessName ?? "?");
        builder.Append(" | hwnd=0x");
        builder.Append(tree.ForegroundWindowHandle.ToString("X"));
        builder.Append(" | elements=");
        builder.Append(tree.Elements.Count);
        builder.Append(" | elapsed=");
        builder.Append(tree.Elapsed.TotalMilliseconds.ToString("F0"));
        builder.Append("ms");

        if (tree.Truncated)
        {
            builder.Append(" | TRUNCATED");
        }

        if (tree.TimedOut)
        {
            builder.Append(" | TIMEOUT");
        }

        if (tree.HadErrors)
        {
            builder.Append(" | ERRORS");
        }

        builder.AppendLine();
        foreach (var element in tree.Elements)
        {
            builder.Append(' ', Math.Clamp(element.Depth, 0, 40) * 2);
            builder.Append('[');
            builder.Append(element.Id);
            builder.Append("] ");
            builder.Append(element.ControlType);

            if (!string.IsNullOrWhiteSpace(element.Name))
            {
                builder.Append(" \"");
                builder.Append(Clean(element.Name));
                builder.Append('"');
            }

            if (!string.IsNullOrWhiteSpace(element.AutomationId))
            {
                builder.Append(" #");
                builder.Append(Clean(element.AutomationId));
            }

            if (element.IsPassword)
            {
                builder.Append(" <password>");
            }
            else if (!string.IsNullOrWhiteSpace(element.Value))
            {
                builder.Append(" = \"");
                builder.Append(Clean(element.Value));
                builder.Append('"');
            }

            builder.Append(" (");
            builder.Append(element.Bounds.X);
            builder.Append(',');
            builder.Append(element.Bounds.Y);
            builder.Append(' ');
            builder.Append(element.Bounds.Width);
            builder.Append('x');
            builder.Append(element.Bounds.Height);
            builder.Append(')');

            if (!element.IsEnabled)
            {
                builder.Append(" disabled");
            }

            if (element.SupportedPatterns.Count > 0)
            {
                builder.Append(" [");
                builder.Append(string.Join(", ", element.SupportedPatterns));
                builder.Append(']');
            }

            builder.AppendLine();
        }

        return builder.ToString();
    }

    private static string Clean(string value) =>
        value.Replace("\r", " ", StringComparison.Ordinal)
            .Replace("\n", " ", StringComparison.Ordinal)
            .Trim();
}
