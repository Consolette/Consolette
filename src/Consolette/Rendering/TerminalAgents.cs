namespace Consolette.Rendering;

public static partial class TerminalDetection
{
    /// <summary>What agents set that do not have the common variable <c>AI_AGENT</c> yet.</summary>
    private static readonly (string Variable, string Name)[] Agents =
    [
        ("CLAUDECODE", "claude-code"),
        ("GEMINI_CLI", "gemini-cli"),
        ("CURSOR_AGENT", "cursor"),
        ("CODEX_SANDBOX", "codex"),
        ("CODEX_CI", "codex"),
        ("CODEX_THREAD_ID", "codex"),
        ("COPILOT_CLI", "copilot-cli"),
        ("AUGMENT_AGENT", "augment"),
        ("OPENCODE", "opencode"),
    ];

    /// <summary>The AI agent that has started the program, or null.</summary>
    internal static string? Agent()
    {
        if (Env("AI_AGENT") is { } said) return !IsOn(said) ? null : said is "1" or "true" or "True" or "yes" or "on" ? "an AI agent" : said;
        return Array.Find(Agents, agent => IsOn(Env(agent.Variable))).Name;
    }

    /// <summary>
    /// True when an agent reads what the program writes into a terminal: every step of a moving picture would be new text for it. In tmux and screen it
    /// reads the finished picture, as a person does.
    /// </summary>
    internal static bool IsReadByAgent() => Agent() is not null && IsOutputInteractive() && Env("TMUX") is null && Env("STY") is null;
}
