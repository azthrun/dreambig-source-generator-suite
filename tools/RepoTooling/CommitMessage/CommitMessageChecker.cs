using System.Text.RegularExpressions;

namespace RepoTooling.CommitMessage;

/// <summary>Checks a commit message against the repo's commit conventions (ADR 0007).</summary>
/// <remarks>
/// Every commit needs a Conventional Commits header whose scope is a known Product short code or <c>repo</c>.
/// A commit with an <c>Agent-Log:</c> trailer (an agent commit) also needs a body explaining why, and the named
/// Agent log must be one of the files the commit adds or changes. Merge commits are not this check's concern: the caller
/// skips them, since whether a commit is a merge depends on its parents, not its message.
/// </remarks>
public static partial class CommitMessageChecker
{
    /// <summary>The scope for work that belongs to no single Product.</summary>
    public const string RepoScope = "repo";

    /// <summary>The trailer naming the session's Agent log.</summary>
    public const string AgentLogTrailer = "Agent-Log";

    /// <summary>The Conventional Commits types accepted in a header.</summary>
    public static IReadOnlyList<string> Types { get; } =
        ["build", "chore", "ci", "docs", "feat", "fix", "perf", "refactor", "revert", "style", "test"];

    /// <summary>
    /// Checks <paramref name="message"/> and returns every problem found; an empty list means the message passes.
    /// </summary>
    /// <param name="message">The message as git hands it to the <c>commit-msg</c> hook or stores it.</param>
    /// <param name="commitFiles">Repo-relative paths (forward slashes) the commit adds or changes.</param>
    /// <param name="shortCodes">The known Product short codes.</param>
    /// <param name="commentChar">
    /// Git strips every line starting with this character when the message comes from the editor, but keeps them for
    /// <c>-m</c>/<c>-F</c>. Heuristic: when the message has a line that is just this character or this character followed
    /// by a space or tab (as git's editor template usually adds), every line starting with the character is ignored;
    /// otherwise none is (e.g. <c>#6 fixed here</c> from <c>-m</c> is kept). Known misses (false pass or reject): an
    /// editor template without comments (<c>--no-status</c>), a <c># Heading</c> line in <c>-m</c>, an explicit
    /// <c>--cleanup</c>/<c>commit.cleanup</c>, and <c>core.commentChar=auto</c>, multi-char or <c>core.commentString</c>
    /// (the CLI falls back to <c>#</c>). Everything below git's scissors line is ignored.
    /// <see langword="null"/> for a message already cleaned up by git (e.g. read from a commit).
    /// </param>
    public static IReadOnlyList<string> Check(
        string message,
        IReadOnlyCollection<string> commitFiles,
        IReadOnlyCollection<string> shortCodes,
        char? commentChar = '#')
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(commitFiles);
        ArgumentNullException.ThrowIfNull(shortCodes);

        var lines = Clean(message, commentChar);
        if (lines.Count == 0)
        {
            return ["Commit message is empty."];
        }

        var header = lines[0];
        var errors = new List<string>();
        CheckHeader(header, shortCodes, errors);

        if (lines.Count > 1 && lines[1].Length > 0)
        {
            errors.Add("Separate the header from the body with a blank line.");
        }

        var paragraphs = Paragraphs(lines.Skip(1));
        var trailers = paragraphs.Count > 0 && IsTrailerBlock(paragraphs[^1]) ? paragraphs[^1] : [];
        var body = trailers.Count > 0 ? paragraphs.Take(paragraphs.Count - 1).ToList() : paragraphs;

        var agentLogs = trailers.Select(AgentLogValue).OfType<string>().ToList();
        var misplaced = body.SelectMany(p => p).Any(l => AgentLogValue(l) is not null);
        if (misplaced)
        {
            errors.Add($"The '{AgentLogTrailer}:' trailer must be in the trailer block at the end of the message.");
        }

        if (agentLogs.Count == 0 && !misplaced)
        {
            return errors;
        }

        if (!body.SelectMany(p => p).Any(l => AgentLogValue(l) is null))
        {
            errors.Add("An agent commit needs a body explaining why the change was made.");
        }

        if (agentLogs.Count > 1)
        {
            errors.Add($"Name exactly one Agent log; found {agentLogs.Count} '{AgentLogTrailer}:' trailers.");
        }
        else if (agentLogs.Count == 1)
        {
            CheckAgentLog(agentLogs[0], commitFiles, errors);
        }

        return errors;
    }

    private static void CheckHeader(string header, IReadOnlyCollection<string> shortCodes, List<string> errors)
    {
        var match = HeaderPattern().Match(header);
        if (!match.Success)
        {
            errors.Add($"Header '{header}' must be '<type>(<scope>): <summary>' (Conventional Commits).");
            return;
        }

        var type = match.Groups["type"].Value;
        if (!Types.Contains(type, StringComparer.Ordinal))
        {
            errors.Add($"Type '{type}' must be one of: {string.Join(", ", Types)}.");
        }

        if (!match.Groups["scope"].Success)
        {
            errors.Add($"Header '{header}' needs a scope: a Product short code or '{RepoScope}', e.g. '{type}({RepoScope}): ...'.");
        }
        else
        {
            var scope = match.Groups["scope"].Value;
            if (scope != RepoScope && !shortCodes.Contains(scope, StringComparer.Ordinal))
            {
                var known = shortCodes.Count == 0 ? "none yet" : string.Join(", ", shortCodes.Order(StringComparer.Ordinal));
                errors.Add($"Scope '{scope}' must be '{RepoScope}' or a known Product short code (known: {known}).");
            }
        }

        if (match.Groups["space"].Value != " " || match.Groups["summary"].Value.Trim().Length == 0)
        {
            errors.Add($"Header '{header}' needs a summary after a single space, e.g. '{type}(...): add X'.");
        }
    }

    private static void CheckAgentLog(string path, IReadOnlyCollection<string> commitFiles, List<string> errors)
    {
        if (!AgentLogPathPattern().IsMatch(path))
        {
            errors.Add($"Agent log '{path}' must be at 'docs/agent-logs/<YYYY-MM-DD>/<HHmm>-<slug>.md' (UTC, lowercase kebab-case slug).");
        }

        if (!commitFiles.Contains(path, StringComparer.Ordinal))
        {
            errors.Add($"Agent log '{path}' must be added or changed in this commit.");
        }
    }

    /// <summary>Applies git's cleanup: drops comments and the scissors section, trailing whitespace, and outer blank lines.</summary>
    private static List<string> Clean(string message, char? commentChar)
    {
        var raws = message.ReplaceLineEndings("\n").Split('\n');
        // Editor mode (a template comment is present): every comment-char line goes; -m/-F: none does.
        var stripComments = commentChar is { } t && raws.Any(l => IsTemplateComment(l, t));
        var lines = new List<string>();
        foreach (var raw in raws)
        {
            if (commentChar is { } c)
            {
                if (IsTemplateComment(raw, c) && raw.AsSpan(1).SequenceEqual(ScissorsLine))
                {
                    break;
                }

                if (stripComments && raw.StartsWith(c))
                {
                    continue;
                }
            }

            lines.Add(raw.TrimEnd());
        }

        // Collapse runs of blank lines and trim them at both ends, as `git stripspace` does.
        var cleaned = new List<string>();
        foreach (var line in lines)
        {
            if (line.Length == 0 && (cleaned.Count == 0 || cleaned[^1].Length == 0))
            {
                continue;
            }

            cleaned.Add(line);
        }

        if (cleaned.Count > 0 && cleaned[^1].Length == 0)
        {
            cleaned.RemoveAt(cleaned.Count - 1);
        }

        return cleaned;
    }

    private static bool IsTemplateComment(string line, char commentChar) =>
        line.Length > 0 && line[0] == commentChar && (line.Length == 1 || line[1] is ' ' or '\t');

    private const string ScissorsLine = " ------------------------ >8 ------------------------";

    private static List<List<string>> Paragraphs(IEnumerable<string> lines)
    {
        var paragraphs = new List<List<string>>();
        List<string>? current = null;
        foreach (var line in lines)
        {
            if (line.Length == 0)
            {
                current = null;
                continue;
            }

            if (current is null)
            {
                current = [];
                paragraphs.Add(current);
            }

            current.Add(line);
        }

        return paragraphs;
    }

    /// <summary>
    /// A paragraph is a trailer block when every line is a <c>Key: value</c> trailer, a folded continuation of the line
    /// above, or the <c>(cherry picked from commit ...)</c> line <c>git cherry-pick -x</c> appends.
    /// </summary>
    private static bool IsTrailerBlock(List<string> paragraph) =>
        IsTrailerLine(paragraph[0])
        && paragraph.Skip(1).All(l => IsTrailerLine(l) || char.IsWhiteSpace(l[0]));

    private static bool IsTrailerLine(string line) =>
        TrailerPattern().IsMatch(line) || line.StartsWith(CherryPickedPrefix, StringComparison.Ordinal);

    private const string CherryPickedPrefix = "(cherry picked from commit ";

    /// <summary>The value of an <c>Agent-Log:</c> trailer line (key matched case-insensitively, as git does), else null.</summary>
    private static string? AgentLogValue(string line)
    {
        var match = TrailerPattern().Match(line);
        return match.Success && string.Equals(match.Groups["key"].Value, AgentLogTrailer, StringComparison.OrdinalIgnoreCase)
            ? match.Groups["value"].Value.Trim()
            : null;
    }

    [GeneratedRegex(@"^(?<type>[^\s(:!]+)(\((?<scope>[^()]*)\))?!?:(?<space>\s*)(?<summary>.*)\z")]
    private static partial Regex HeaderPattern();

    [GeneratedRegex(@"^(?<key>[A-Za-z0-9][A-Za-z0-9-]*)\s*:(?<value>.*)\z")]
    private static partial Regex TrailerPattern();

    [GeneratedRegex(@"^docs/agent-logs/\d{4}-\d{2}-\d{2}/\d{4}-[a-z0-9]+(-[a-z0-9]+)*\.md\z")]
    private static partial Regex AgentLogPathPattern();
}
