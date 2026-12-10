namespace RepoTooling.Tests;

/// <summary>
/// Guards the release workflow's promises that a typo could silently break: the tag trigger, Trusted Publishing
/// without secrets, publishing only on a tag push, and short-lived package artifacts. Its steps are proved by a dry run.
/// </summary>
public sealed class ReleaseWorkflowTests
{
    private static readonly string Workflow = File.ReadAllText(Path.Combine(RepoPaths.Root, ".github/workflows/release.yml")).Replace("\r\n", "\n", StringComparison.Ordinal);

    [Fact]
    public void Triggers_only_on_release_tags_or_a_manual_dry_run()
    {
        var on = Section("\non:\n", "\npermissions:");
        Assert.Contains("  push:\n    tags:\n      - 'DreamBig.*/v*'\n", on, StringComparison.Ordinal);
        Assert.Contains("  workflow_dispatch:\n", on, StringComparison.Ordinal);
        Assert.DoesNotContain("branches", on, StringComparison.Ordinal);
        Assert.DoesNotContain("pull_request", on, StringComparison.Ordinal);
    }

    [Fact]
    public void Gates_on_release_notes_before_building() =>
        Assert.True(
            Workflow.IndexOf("tools/release-gate.cs", StringComparison.Ordinal) is > 0 and var gate
            && gate < Workflow.IndexOf("dotnet build", StringComparison.Ordinal));

    [Fact]
    public void Publishes_through_Trusted_Publishing_without_secrets()
    {
        Assert.DoesNotContain("secrets.", Workflow, StringComparison.Ordinal);
        Assert.Contains("uses: NuGet/login@", Workflow, StringComparison.Ordinal);
        Assert.Contains("id-token: write", Section("  publish:", null), StringComparison.Ordinal);
        Assert.DoesNotContain("id-token", Section("  build:", "  publish:"), StringComparison.Ordinal);
    }

    [Fact]
    public void Publishes_only_on_a_tag_push() =>
        Assert.Contains("    if: github.event_name == 'push'\n", Section("  publish:", "    steps:"), StringComparison.Ordinal);

    [Fact]
    public void Uploads_packages_and_symbols_for_one_day()
    {
        var upload = Section("uses: actions/upload-artifact@", "- name: Summary");
        Assert.Contains("*.nupkg", upload, StringComparison.Ordinal);
        Assert.Contains("*.snupkg", upload, StringComparison.Ordinal);
        Assert.Contains("retention-days: 1\n", upload, StringComparison.Ordinal);
    }

    private static string Section(string start, string? end)
    {
        var from = Workflow.IndexOf(start, StringComparison.Ordinal);
        Assert.True(from >= 0, $"'{start}' not found in release.yml.");
        var to = end is null ? Workflow.Length : Workflow.IndexOf(end, from + start.Length, StringComparison.Ordinal);
        Assert.True(to >= 0, $"'{end}' not found after '{start}' in release.yml.");
        return Workflow[from..to];
    }
}
