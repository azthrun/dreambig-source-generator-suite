using RepoTooling.CommitMessage;

namespace RepoTooling.Tests;

public sealed class CommitMessageCheckerTests
{
    private const string Log = "docs/agent-logs/2026-12-10/1354-commit-checker.md";
    private static readonly string[] Codes = ["FOO", "BAR"];
    private static readonly string[] WithLog = [Log, "tools/x.cs"];

    [Theory]
    [InlineData("feat(repo): add a tool")]
    [InlineData("fix(FOO): handle nulls")]
    [InlineData("refactor(BAR)!: drop the old API")]
    [InlineData("docs(repo): explain\n\nSome body.\n\nRefs: #6")]
    public void Manual_commit_needs_only_a_valid_header(string message) =>
        Assert.Empty(Check(message, []));

    [Fact]
    public void Agent_commit_with_body_and_staged_log_passes() =>
        Assert.Empty(Check($"feat(repo): add checker\n\nWhy it was needed.\n\nRefs: #6\nAgent-Log: {Log}\n", WithLog));

    [Theory]
    [InlineData("Add a tool")]
    [InlineData("feat add a tool")]
    [InlineData("")]
    public void Header_not_in_Conventional_Commits_form_is_rejected(string header) =>
        AssertSingleError(header, header.Length == 0 ? "empty" : "Conventional Commits");

    [Theory]
    [InlineData("feature(repo): x")]
    [InlineData("Feat(repo): x")]
    public void Unknown_type_is_rejected(string message) =>
        AssertSingleError(message, "must be one of");

    [Fact]
    public void Missing_scope_is_rejected() =>
        AssertSingleError("feat: add a tool", "needs a scope");

    [Theory]
    [InlineData("feat(BAZ): x")]
    [InlineData("feat(foo): x")]
    [InlineData("feat(): x")]
    [InlineData("feat(REPO): x")]
    public void Scope_that_is_neither_repo_nor_a_known_short_code_is_rejected(string message) =>
        AssertSingleError(message, "known Product short code (known: BAR, FOO)");

    [Fact]
    public void Scope_error_says_when_no_Products_exist()
    {
        var error = Assert.Single(CommitMessageChecker.Check("feat(FOO): x", [], []));
        Assert.Contains("known: none yet", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("feat(repo):")]
    [InlineData("feat(repo): ")]
    [InlineData("feat(repo):add")]
    [InlineData("feat(repo):  add")]
    public void Missing_summary_or_wrong_spacing_is_rejected(string message) =>
        AssertSingleError(message, "summary after a single space");

    [Fact]
    public void Body_must_be_separated_from_header_by_a_blank_line() =>
        AssertSingleError("feat(repo): x\nbody right below", "blank line");

    [Fact]
    public void Agent_commit_without_body_is_rejected() =>
        AssertSingleError($"feat(repo): x\n\nRefs: #6\nAgent-Log: {Log}", "needs a body", WithLog);

    [Fact]
    public void Agent_commit_whose_log_is_not_in_the_commit_is_rejected() =>
        AssertSingleError($"feat(repo): x\n\nWhy.\n\nAgent-Log: {Log}", "added or changed in this commit", ["tools/x.cs"]);

    [Theory]
    [InlineData("docs/agent-logs/2026-12-10/commit-checker.md")]
    [InlineData("docs/agent-logs/2026-12-10/1354-Commit_Checker.md")]
    [InlineData("docs/agent-logs/1354-commit-checker.md")]
    [InlineData("notes/1354-commit-checker.md")]
    public void Agent_log_outside_the_log_layout_is_rejected(string path) =>
        AssertSingleError($"feat(repo): x\n\nWhy.\n\nAgent-Log: {path}", "docs/agent-logs/<YYYY-MM-DD>/<HHmm>-<slug>.md", [path]);

    [Fact]
    public void Empty_agent_log_trailer_is_rejected()
    {
        var errors = Check("feat(repo): x\n\nWhy.\n\nAgent-Log:", WithLog);
        Assert.Contains(errors, e => e.Contains("docs/agent-logs/<YYYY-MM-DD>", StringComparison.Ordinal));
    }

    [Fact]
    public void Agent_log_trailer_key_matches_case_insensitively_like_git() =>
        AssertSingleError("feat(repo): x\n\nagent-log: " + Log, "needs a body", WithLog);

    [Fact]
    public void Two_agent_log_trailers_are_rejected() =>
        AssertSingleError($"feat(repo): x\n\nWhy.\n\nAgent-Log: {Log}\nAgent-Log: {Log}", "exactly one", WithLog);

    [Fact]
    public void Agent_log_trailer_outside_the_final_trailer_block_is_rejected() =>
        AssertSingleError($"feat(repo): x\n\nWhy.\nAgent-Log: {Log}\n\nMore text.", "trailer block at the end", WithLog);

    [Fact]
    public void Git_comments_and_the_scissors_section_are_ignored()
    {
        var message = $"# Please enter the commit message\nfeat(repo): x\n\nWhy.\n# comment\n\nAgent-Log: {Log}\n\n"
            + "# ------------------------ >8 ------------------------\ndiff --git a/x b/x\nAgent-Log: elsewhere.md\n";
        Assert.Empty(Check(message, WithLog));
    }

    [Fact]
    public void Comments_are_kept_when_the_message_is_already_clean()
    {
        var errors = CommitMessageChecker.Check("# not a comment", [], Codes, commentChar: null);
        Assert.Contains("Conventional Commits", Assert.Single(errors), StringComparison.Ordinal);
    }

    [Fact]
    public void Windows_line_endings_and_extra_blank_lines_are_tolerated() =>
        Assert.Empty(Check($"\r\n\r\nfeat(repo): x  \r\n\r\n\r\nWhy.\r\n\r\nAgent-Log: {Log}\r\n\r\n", WithLog));

    [Theory]
    [InlineData("Merge branch 'main' into feature")]
    [InlineData("Merge the two tools")]
    public void Merge_like_header_gets_no_exemption(string message) =>
        AssertSingleError(message, "Conventional Commits");

    [Fact]
    public void Comment_char_lines_are_kept_in_a_message_without_template_comments() =>
        Assert.Empty(Check($"feat(repo): x\n\n#6 fixed here\n\nAgent-Log: {Log}", WithLog));

    [Fact]
    public void Every_comment_char_line_is_dropped_in_an_editor_message() =>
        AssertSingleError($"feat(repo): x\n\n#6 fixed here\n\nAgent-Log: {Log}\n# Please enter the commit message\n", "needs a body", WithLog);

    [Fact]
    public void Other_comment_char_and_its_scissors_line_are_honoured()
    {
        var message = $"feat(repo): x\n\n;6 dropped\n; Please enter the commit message\n\nAgent-Log: {Log}\n"
            + "; ------------------------ >8 ------------------------\nWhy, below the scissors.\n";
        var error = Assert.Single(CommitMessageChecker.Check(message, WithLog, Codes, commentChar: ';'));
        Assert.Contains("needs a body", error, StringComparison.Ordinal);
        Assert.Empty(CommitMessageChecker.Check($"feat(repo): x\n\n#6 kept\n; comment\n\nAgent-Log: {Log}", WithLog, Codes, ';'));
    }

    [Fact]
    public void Folded_continuation_lines_belong_to_the_trailer_block() =>
        Assert.Empty(Check($"feat(repo): x\n\nWhy.\n\nCo-authored-by: A\n  folded on\nAgent-Log: {Log}", WithLog));

    [Fact]
    public void Bare_comment_char_and_tab_comments_are_ignored() =>
        AssertSingleError($"feat(repo): x\n\n#\n#\tmodified: x\n\nAgent-Log: {Log}", "needs a body", WithLog);

    [Fact]
    public void Cherry_picked_line_belongs_to_the_trailer_block() =>
        Assert.Empty(Check($"feat(repo): x\n\nWhy.\n\nAgent-Log: {Log}\n(cherry picked from commit 0123abc)", WithLog));

    [Fact]
    public void Trailer_like_body_paragraph_before_the_trailer_block_counts_as_body() =>
        Assert.Empty(Check($"feat(repo): x\n\nWhy: because\n\nRefs: #6\nAgent-Log: {Log}", WithLog));

    [Fact]
    public void Trailer_like_lines_in_the_only_paragraph_are_trailers_not_body() =>
        AssertSingleError($"feat(repo): x\n\nWhy: because\nAgent-Log: {Log}", "needs a body", WithLog);

    [Fact]
    public void Every_problem_is_reported() =>
        Assert.Equal(3, Check($"feature(BAZ): x\nWhy.\n\nAgent-Log: {Log}", WithLog).Count);

    private static IReadOnlyList<string> Check(string message, IReadOnlyCollection<string> files) =>
        CommitMessageChecker.Check(message, files, Codes);

    private static void AssertSingleError(string message, string expected, IReadOnlyCollection<string>? files = null)
    {
        var error = Assert.Single(Check(message, files ?? []));
        Assert.Contains(expected, error, StringComparison.Ordinal);
    }
}
