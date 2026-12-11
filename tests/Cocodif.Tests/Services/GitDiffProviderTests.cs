using Sanet.Cocodif.Services;
using Shouldly;
using Xunit;

namespace Sanet.Cocodif.Tests.Services;

public class GitDiffProviderTests
{
    [Fact]
    public async Task GetUnifiedDiffAsync_EmptyBaseRef_ThrowsArgumentException()
    {
        await Should.ThrowAsync<ArgumentException>(
            () => GitDiffProvider.GetUnifiedDiffAsync(Path.GetTempPath(), "  "));
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_ReturnsDiffOfCommittedChanges()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("hello.txt", "one\n"));

        // Commit the change so the diff is base..HEAD rather than the working tree.
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "hello.txt"), "one\ntwo\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "append line");

        var diff = await GitDiffProvider.GetUnifiedDiffAsync(repo.Path, baseRef);

        diff.ShouldContain("+++ b/hello.txt");
        diff.ShouldContain("+two");

        var changedLines = UnifiedDiffParser.Parse(diff);
        changedLines.ShouldContainKey("hello.txt");
        changedLines["hello.txt"].ShouldContain(2);
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_UncommittedChanges_AreNotIncluded()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("hello.txt", "one\n"));

        // The provider compares base..HEAD, so uncommitted edits must not appear.
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "hello.txt"), "one\ntwo\n");

        var diff = await GitDiffProvider.GetUnifiedDiffAsync(repo.Path, baseRef);

        diff.ShouldNotContain("+two");
    }

    [Fact]
    public async Task GetRepositoryRootAsync_FromSubdirectory_ReturnsRepositoryRoot()
    {
        using var repo = TemporaryGitRepository.Create();
        await repo.InitAsync(("src/A.cs", "one\n"));

        var root = await GitDiffProvider.GetRepositoryRootAsync(Path.Combine(repo.Path, "src"));

        File.Exists(Path.Combine(root, "src", "A.cs")).ShouldBeTrue();
        Path.GetFileName(root).ShouldBe(Path.GetFileName(repo.Path));
    }

    [Fact]
    public async Task GetRepositoryRootAsync_ThroughSymlinkedDirectory_ReturnsRepositoryRoot()
    {
        if (OperatingSystem.IsWindows())
            return; // Creating symlinks requires elevated privileges on Windows.

        using var repo = TemporaryGitRepository.Create();
        await repo.InitAsync(("a/b/A.cs", "one\n"));

        var linkPath = Path.Combine(repo.Path, "link");
        Directory.CreateSymbolicLink(linkPath, Path.Combine(repo.Path, "a", "b"));

        var root = await GitDiffProvider.GetRepositoryRootAsync(linkPath);
        var prefix = await GitDiffProvider.GetRepositoryPrefixAsync(linkPath);

        // The lexical ../.. from Git's physical prefix must not escape the repo.
        File.Exists(Path.Combine(root, "a", "b", "A.cs")).ShouldBeTrue();
        Path.GetFileName(root).ShouldBe(Path.GetFileName(repo.Path));
        prefix.ShouldBe("a/b/");
    }

    [Fact]
    public async Task GetRepositoryRootAsync_NotARepository_ThrowsInvalidOperationException()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cocodif-not-a-repo-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            var ex = await Should.ThrowAsync<InvalidOperationException>(
                () => GitDiffProvider.GetRepositoryRootAsync(directory));

            ex.Message.ShouldContain("git rev-parse failed");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task GetRepositoryPrefixAsync_NotARepository_ThrowsInvalidOperationException()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cocodif-not-a-repo-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            var ex = await Should.ThrowAsync<InvalidOperationException>(
                () => GitDiffProvider.GetRepositoryPrefixAsync(directory));

            ex.Message.ShouldContain("git rev-parse failed");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_FromSubdirectory_EmitsRepositoryRelativePaths()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(
            ("src/A.cs", "one\n"),
            ("src/other/B.cs", "one\n"),
            ("root.txt", "one\n"));

        await File.WriteAllTextAsync(Path.Combine(repo.Path, "src/A.cs"), "one\ntwo\n");
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "src/other/B.cs"), "one\ntwo\n");
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "root.txt"), "one\ntwo\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "changes");

        // The provider always emits repository-relative paths; Program aligns
        // coverage normalization to the repository root.
        var diff = await GitDiffProvider.GetUnifiedDiffAsync(
            Path.Combine(repo.Path, "src"), baseRef);

        var changedLines = UnifiedDiffParser.Parse(diff);
        changedLines.ShouldContainKey("src/A.cs");
        changedLines.ShouldContainKey("src/other/B.cs");
        changedLines.ShouldContainKey("root.txt");
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_RenameFromOutsideRoot_IsStillDetectedAsRename()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("outside/A.cs", "one\ntwo\n"));

        Directory.CreateDirectory(Path.Combine(repo.Path, "src"));
        await repo.RunAsync("mv", "outside/A.cs", "src/A.cs");
        await repo.RunAsync("commit", "-q", "-m", "move file");

        var diff = await GitDiffProvider.GetUnifiedDiffAsync(
            Path.Combine(repo.Path, "src"), baseRef);

        diff.ShouldContain("rename from outside/A.cs");
        diff.ShouldContain("rename to src/A.cs");
        // A pure rename has no hunks, so no lines are reported as changed.
        UnifiedDiffParser.Parse(diff).ShouldBeEmpty();
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_ForcesParserPrefixes_WhenGitPrefixesAreDisabled()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("a/file.txt", "one\n"));

        // With diff.noprefix the raw header would be "+++ a/file.txt", which the
        // parser would misread as a synthetic prefix and strip to "file.txt".
        await repo.RunAsync("config", "diff.noprefix", "true");

        await File.WriteAllTextAsync(Path.Combine(repo.Path, "a/file.txt"), "one\ntwo\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "append line");

        var diff = await GitDiffProvider.GetUnifiedDiffAsync(repo.Path, baseRef);

        diff.ShouldContain("+++ b/a/file.txt");
        var changedLines = UnifiedDiffParser.Parse(diff);
        changedLines.ShouldContainKey("a/file.txt");
        changedLines["a/file.txt"].ShouldBe([2]);
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_DisablesTextConv_SoCoordinatesMatchSource()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(
            ("file.txt", "one\ntwo\nthree\n"),
            (".gitattributes", "*.txt diff=strip-first\n"));
        await repo.RunAsync("config", "diff.strip-first.textconv", "tail -n +2");

        // The textconv filter drops the first line; without --no-textconv the
        // change would be reported on line 1 instead of line 2.
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "file.txt"), "one\nTWO\nthree\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "change line two");

        var diff = await GitDiffProvider.GetUnifiedDiffAsync(repo.Path, baseRef);

        var changedLines = UnifiedDiffParser.Parse(diff);
        changedLines["file.txt"].ShouldBe([2]);
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_InvalidBaseRef_ThrowsWithGitError()
    {
        using var repo = TemporaryGitRepository.Create();
        await repo.InitAsync(("hello.txt", "one\n"));

        var ex = await Should.ThrowAsync<InvalidOperationException>(
            () => GitDiffProvider.GetUnifiedDiffAsync(repo.Path, "ref-that-does-not-exist"));

        ex.Message.ShouldContain("git diff failed");
        ex.Message.ShouldContain("ref-that-does-not-exist");
    }

    [Fact]
    public async Task GetUnifiedDiffAsync_NotARepository_ThrowsInvalidOperationException()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"cocodif-not-a-repo-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);

        try
        {
            var ex = await Should.ThrowAsync<InvalidOperationException>(
                () => GitDiffProvider.GetUnifiedDiffAsync(directory, "HEAD"));

            ex.Message.ShouldContain("git diff failed");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
