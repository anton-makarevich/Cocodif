using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;
using Shouldly;
using Xunit;

namespace Sanet.Cocodif.Tests;

public class CliIntegrationTests
{
    [Fact]
    public async Task RunAsync_MissingCoverageFile_ReturnsExitCode3()
    {
        var result = await Program.RunAsync(
            [new FileInfo("nonexistent.xml")],
            "auto",
            new FileInfo("nonexistent.txt"),
            null,
            "**/*",
            "",
            "Test",
            "markdown",
            null,
            null);

        result.ShouldBe(3);
    }

    [Fact]
    public async Task RunAsync_MissingChangedFiles_ReturnsExitCode3()
    {
        var tempDir = Path.GetTempPath();
        var covPath = Path.Combine(tempDir, $"test-cov-{Guid.NewGuid():N}.xml");
        await File.WriteAllTextAsync(covPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <CoverageSession><Modules></Modules></CoverageSession>
            """);

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                new FileInfo("nonexistent.txt"),
                null,
                "**/*",
                "",
                "Test",
                "markdown",
                null,
                null);

            result.ShouldBe(3);
        }
        finally
        {
            File.Delete(covPath);
        }
    }

    [Fact]
    public async Task RunAsync_InvalidFormat_ReturnsExitCode2()
    {
        var result = await Program.RunAsync(
            [],
            "badformat",
            new FileInfo("nonexistent.txt"),
            null,
            "**/*",
            "",
            "Test",
            "markdown",
            null,
            null);

        result.ShouldBe(2);
    }

    [Fact]
    public async Task RunAsync_FailUnder_BelowThreshold_ReturnsExitCode1()
    {
        var tempDir = Path.GetTempPath();
        var guid = Guid.NewGuid().ToString("N");
        var covPath = Path.Combine(tempDir, $"cov-{guid}.xml");
        var changedPath = Path.Combine(tempDir, $"changed-{guid}.txt");
        var outputPath = Path.Combine(tempDir, $"report-{guid}.md");

        await File.WriteAllTextAsync(covPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <CoverageSession>
              <Modules>
                <Module>
                  <Files>
                    <File uid="1" fullPath="/repo/src/A.cs" />
                  </Files>
                  <Classes>
                    <Class>
                      <Methods>
                        <Method>
                          <SequencePoints>
                            <SequencePoint vc="0" fileid="1" sl="1" />
                            <SequencePoint vc="0" fileid="1" sl="2" />
                          </SequencePoints>
                        </Method>
                      </Methods>
                    </Class>
                  </Classes>
                </Module>
              </Modules>
            </CoverageSession>
            """);

        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                80.0);

            result.ShouldBe(1);
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_FailUnder_AboveThreshold_ReturnsExitCode0()
    {
        var tempDir = Path.GetTempPath();
        var guid = Guid.NewGuid().ToString("N");
        var covPath = Path.Combine(tempDir, $"cov-{guid}.xml");
        var changedPath = Path.Combine(tempDir, $"changed-{guid}.txt");
        var outputPath = Path.Combine(tempDir, $"report-{guid}.md");

        await File.WriteAllTextAsync(covPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <CoverageSession>
              <Modules>
                <Module>
                  <Files>
                    <File uid="1" fullPath="/repo/src/A.cs" />
                  </Files>
                  <Classes>
                    <Class>
                      <Methods>
                        <Method>
                          <SequencePoints>
                            <SequencePoint vc="1" fileid="1" sl="1" />
                            <SequencePoint vc="1" fileid="1" sl="2" />
                          </SequencePoints>
                        </Method>
                      </Methods>
                    </Class>
                  </Classes>
                </Module>
              </Modules>
            </CoverageSession>
            """);

        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                80.0);

            result.ShouldBe(0);
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_CoveredAndUncoveredLines_ComputesRealCoverage()
    {
        var tempDir = Path.GetTempPath();
        var guid = Guid.NewGuid().ToString("N");
        var covPath = Path.Combine(tempDir, $"cov-{guid}.xml");
        var changedPath = Path.Combine(tempDir, $"changed-{guid}.txt");
        var outputPath = Path.Combine(tempDir, $"report-{guid}.md");

        await File.WriteAllTextAsync(covPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <CoverageSession>
              <Modules>
                <Module>
                  <Files>
                    <File uid="1" fullPath="/repo/src/A.cs" />
                  </Files>
                  <Classes>
                    <Class>
                      <Methods>
                        <Method>
                          <SequencePoints>
                            <SequencePoint vc="1" fileid="1" sl="1" />
                            <SequencePoint vc="1" fileid="1" sl="2" />
                            <SequencePoint vc="0" fileid="1" sl="3" />
                          </SequencePoints>
                        </Method>
                      </Methods>
                    </Class>
                  </Classes>
                </Module>
              </Modules>
            </CoverageSession>
            """);

        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                60.0);

            result.ShouldBe(0);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("66.7%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_MultipleCoverageFiles_MergesResults()
    {
        var tempDir = Path.GetTempPath();
        var guid = Guid.NewGuid().ToString("N");
        var cov1Path = Path.Combine(tempDir, $"cov1-{guid}.xml");
        var cov2Path = Path.Combine(tempDir, $"cov2-{guid}.xml");
        var changedPath = Path.Combine(tempDir, $"changed-{guid}.txt");
        var outputPath = Path.Combine(tempDir, $"report-{guid}.md");

        await File.WriteAllTextAsync(cov1Path, """
            <?xml version="1.0" encoding="utf-8"?>
            <CoverageSession>
              <Modules>
                <Module>
                  <Files>
                    <File uid="1" fullPath="/repo/src/A.cs" />
                  </Files>
                  <Classes>
                    <Class>
                      <Methods>
                        <Method>
                          <SequencePoints>
                            <SequencePoint vc="0" fileid="1" sl="10" />
                          </SequencePoints>
                        </Method>
                      </Methods>
                    </Class>
                  </Classes>
                </Module>
              </Modules>
            </CoverageSession>
            """);

        await File.WriteAllTextAsync(cov2Path, """
            <?xml version="1.0" encoding="utf-8"?>
            <CoverageSession>
              <Modules>
                <Module>
                  <Files>
                    <File uid="1" fullPath="/repo/src/B.cs" />
                  </Files>
                  <Classes>
                    <Class>
                      <Methods>
                        <Method>
                          <SequencePoints>
                            <SequencePoint vc="0" fileid="1" sl="5" />
                          </SequencePoints>
                        </Method>
                      </Methods>
                    </Class>
                  </Classes>
                </Module>
              </Modules>
            </CoverageSession>
            """);

        await File.WriteAllTextAsync(changedPath, "src/A.cs\nsrc/B.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(cov1Path), new FileInfo(cov2Path)],
                "auto",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                null);

            result.ShouldBe(0);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("src/A.cs");
            content.ShouldContain("src/B.cs");
        }
        finally
        {
            File.Delete(cov1Path);
            File.Delete(cov2Path);
            File.Delete(changedPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_WithDiffOnly_ComputesPatchCoverageAndDerivesFiles()
    {
        var tempDir = Path.GetTempPath();
        var guid = Guid.NewGuid().ToString("N");
        var covPath = Path.Combine(tempDir, $"cov-{guid}.xml");
        var diffPath = Path.Combine(tempDir, $"changes-{guid}.diff");
        var outputPath = Path.Combine(tempDir, $"report-{guid}.md");

        await File.WriteAllTextAsync(covPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <CoverageSession>
              <Modules>
                <Module>
                  <Files>
                    <File uid="1" fullPath="/repo/src/A.cs" />
                  </Files>
                  <Classes>
                    <Class>
                      <Methods>
                        <Method>
                          <SequencePoints>
                            <SequencePoint vc="1" fileid="1" sl="10" />
                            <SequencePoint vc="1" fileid="1" sl="11" />
                            <SequencePoint vc="0" fileid="1" sl="12" />
                          </SequencePoints>
                        </Method>
                      </Methods>
                    </Class>
                  </Classes>
                </Module>
              </Modules>
            </CoverageSession>
            """);

        // The diff fully covers lines 10-11 while line 12 is a pre-existing gap.
        await File.WriteAllTextAsync(diffPath, """
            diff --git a/src/A.cs b/src/A.cs
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -9,0 +10,2 @@
            +changed one
            +changed two
            """);

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                null,
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                100.0,
                new FileInfo(diffPath));

            result.ShouldBe(0);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("src/A.cs");
            content.ShouldContain("| diff | 2 | - | 100.0% |");
            content.ShouldContain("Overall diff coverage**: 100.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(diffPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_MissingDiffFile_ReturnsExitCode3()
    {
        var result = await Program.RunAsync(
            [],
            "auto",
            null,
            null,
            "**/*",
            "",
            "Test",
            "markdown",
            null,
            null,
            new FileInfo("nonexistent.diff"));

        result.ShouldBe(3);
    }

    [Fact]
    public async Task RunAsync_NoChangedFilesOrDiff_ReturnsExitCode2()
    {
        var result = await Program.RunAsync(
            [],
            "auto",
            null,
            null,
            "**/*",
            "",
            "Test",
            "markdown",
            null,
            null);

        result.ShouldBe(2);
    }

    [Fact]
    public async Task RunAsync_DiffAndBase_ReturnsExitCode2()
    {
        var result = await Program.RunAsync(
            [],
            "auto",
            null,
            null,
            "**/*",
            "",
            "Test",
            "markdown",
            null,
            null,
            new FileInfo("changes.diff"),
            "origin/main");

        result.ShouldBe(2);
    }

    [Fact]
    public async Task RunAsync_InvalidOutputFormat_ReturnsExitCode2()
    {
        var covPath = await CreateCoverageFileAsync("/repo/src/A.cs", (1, 1));
        var changedPath = Path.Combine(Path.GetTempPath(), $"changed-{Guid.NewGuid():N}.txt");
        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "xml",
                null,
                null);

            result.ShouldBe(2);
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
        }
    }

    [Fact]
    public async Task RunAsync_JsonOutput_WritesJsonReport()
    {
        var guid = Guid.NewGuid().ToString("N");
        var covPath = await CreateCoverageFileAsync("/repo/src/A.cs", (1, 1));
        var changedPath = Path.Combine(Path.GetTempPath(), $"changed-{guid}.txt");
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{guid}.json");
        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "json",
                new FileInfo(outputPath),
                null);

            result.ShouldBe(0);

            var doc = JsonDocument.Parse(await File.ReadAllTextAsync(outputPath));
            doc.RootElement.GetProperty("title").GetString().ShouldBe("Test");
            doc.RootElement.GetProperty("summary").GetProperty("scope").GetString()
                .ShouldBe("whole file");
            doc.RootElement.GetProperty("files")[0].GetProperty("path").GetString()
                .ShouldBe("src/A.cs");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_BothOutput_WritesMarkdownAndJsonFiles()
    {
        var guid = Guid.NewGuid().ToString("N");
        var covPath = await CreateCoverageFileAsync("/repo/src/A.cs", (1, 1));
        var changedPath = Path.Combine(Path.GetTempPath(), $"changed-{guid}.txt");
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{guid}.out");
        var markdownPath = Path.ChangeExtension(outputPath, ".md");
        var jsonPath = Path.ChangeExtension(outputPath, ".json");
        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "both",
                new FileInfo(outputPath),
                null);

            result.ShouldBe(0);
            File.Exists(markdownPath).ShouldBeTrue();
            File.Exists(jsonPath).ShouldBeTrue();
            (await File.ReadAllTextAsync(markdownPath)).ShouldContain("src/A.cs");
            JsonDocument.Parse(await File.ReadAllTextAsync(jsonPath))
                .RootElement.GetProperty("title").GetString().ShouldBe("Test");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
            File.Delete(markdownPath);
            File.Delete(jsonPath);
        }
    }

    [Fact]
    public async Task RunAsync_WithBase_ComputesPatchCoverageFromGitDiff()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("src/A.cs", "line one\n"));

        // Add a new line to the committed history so it becomes part of the diff.
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "src/A.cs"), "line one\nline two\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "add line");

        var guid = Guid.NewGuid().ToString("N");
        var covPath = await CreateCoverageFileAsync(
            Path.Combine(repo.Path, "src/A.cs"), (2, 1));
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{guid}.md");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                null,
                new DirectoryInfo(repo.Path),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                100.0,
                null,
                baseRef);

            result.ShouldBe(0);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("src/A.cs");
            content.ShouldContain("Overall diff coverage**: 100.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_WithBaseAndSubdirectoryRoot_RebasesDiffPathsToRoot()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(
            ("src/A.cs", "one\n"),
            ("root.txt", "one\n"));

        await File.WriteAllTextAsync(Path.Combine(repo.Path, "src/A.cs"), "one\ntwo\n");
        await File.WriteAllTextAsync(Path.Combine(repo.Path, "root.txt"), "one\ntwo\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "changes");

        var covPath = await CreateCoverageFileAsync(
            Path.Combine(repo.Path, "src/A.cs"), (2, 0));
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{Guid.NewGuid():N}.md");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                null,
                new DirectoryInfo(Path.Combine(repo.Path, "src")),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                80.0,
                null,
                baseRef);

            // The uncovered added line must fail the threshold, not produce a
            // false 100% report from unmatched paths.
            result.ShouldBe(1);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("| `A.cs` | diff | 1 | 2 | 0.0% |");
            content.ShouldContain("Overall diff coverage**: 0.0%");
            content.ShouldNotContain("root.txt");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_WithBaseAndSymlinkedRoot_RebasesDiffPathsToPhysicalRoot()
    {
        if (OperatingSystem.IsWindows())
            return; // Creating symlinks requires elevated privileges on Windows.

        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("a/b/A.cs", "one\n"));

        await File.WriteAllTextAsync(Path.Combine(repo.Path, "a/b/A.cs"), "one\ntwo\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "add line");

        var linkPath = Path.Combine(repo.Path, "link");
        Directory.CreateSymbolicLink(linkPath, Path.Combine(repo.Path, "a", "b"));

        var covPath = await CreateCoverageFileAsync(
            Path.Combine(linkPath, "A.cs"), (2, 0));
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{Guid.NewGuid():N}.md");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                null,
                new DirectoryInfo(linkPath),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                80.0,
                null,
                baseRef);

            result.ShouldBe(1);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("| `A.cs` | diff | 1 | 2 | 0.0% |");
            content.ShouldContain("Overall diff coverage**: 0.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_InvalidBaseRef_ReturnsExitCode1()
    {
        using var repo = TemporaryGitRepository.Create();
        await repo.InitAsync(("src/A.cs", "line one\n"));

        var result = await Program.RunAsync(
            [],
            "auto",
            null,
            new DirectoryInfo(repo.Path),
            "**/*",
            "",
            "Test",
            "markdown",
            null,
            null,
            null,
            "ref-that-does-not-exist");

        result.ShouldBe(1);
    }

    [Fact]
    public async Task RunAsync_BlankBaseRefWithoutChangedFiles_ReturnsExitCode2()
    {
        var result = await Program.RunAsync(
            [],
            "auto",
            null,
            null,
            "**/*",
            "",
            "Test",
            "markdown",
            null,
            null,
            null,
            "   ");

        result.ShouldBe(2);
    }

    [Fact]
    public async Task Main_WithDiffArgument_GeneratesReport()
    {
        var guid = Guid.NewGuid().ToString("N");
        var covPath = await CreateCoverageFileAsync("/repo/src/A.cs", (10, 1), (11, 0));
        var diffPath = Path.Combine(Path.GetTempPath(), $"changes-{guid}.diff");
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{guid}.md");

        await File.WriteAllTextAsync(diffPath, """
            diff --git a/src/A.cs b/src/A.cs
            --- a/src/A.cs
            +++ b/src/A.cs
            @@ -9,0 +10,2 @@
            +changed one
            +changed two
            """);

        try
        {
            var exitCode = await Program.Main(
            [
                "--coverage", covPath,
                "--diff", diffPath,
                "--root", "/repo",
                "--title", "CLI",
                "--output", outputPath
            ]);

            exitCode.ShouldBe(0);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("src/A.cs");
            content.ShouldContain("Overall diff coverage**: 50.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(diffPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Main_WithBaseFromSubdirectoryWithoutRoot_UsesRepositoryRootForCoverage()
    {
        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("src/A.cs", "one\n"));

        await File.WriteAllTextAsync(Path.Combine(repo.Path, "src/A.cs"), "one\ntwo\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "add line");

        // Git resolves symlinked path components (for example /var on macOS);
        // use its representation so coverage paths match the CLI's working directory.
        var canonicalRoot = (await repo.RunAsync("rev-parse", "--show-toplevel")).Trim();
        var covPath = await CreateCoverageFileAsync(
            Path.Combine(canonicalRoot, "src/A.cs"), (2, 1));
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{Guid.NewGuid():N}.json");

        try
        {
            var (exitCode, _, stderr) = await RunCliAsync(
                Path.Combine(canonicalRoot, "src"),
                "-c", covPath,
                "--base", baseRef,
                "--output-format", "json",
                "-o", outputPath);

            exitCode.ShouldBe(0, stderr);

            var doc = JsonDocument.Parse(await File.ReadAllTextAsync(outputPath));
            var file = doc.RootElement.GetProperty("files")[0];
            file.GetProperty("path").GetString().ShouldBe("src/A.cs");
            file.GetProperty("scope").GetString().ShouldBe("diff");
            file.GetProperty("coveragePercent").GetDouble().ShouldBe(100.0);
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_WithBaseAndSymlinkedRoot_AcceptsPhysicalCoveragePaths()
    {
        if (OperatingSystem.IsWindows())
            return; // Creating symlinks requires elevated privileges on Windows.

        using var repo = TemporaryGitRepository.Create();
        var baseRef = await repo.InitAsync(("a/b/sub/X.cs", "one\n"));

        await File.WriteAllTextAsync(Path.Combine(repo.Path, "a/b/sub/X.cs"), "one\ntwo\n");
        await repo.RunAsync("add", ".");
        await repo.RunAsync("commit", "-q", "-m", "add line");

        var linkPath = Path.Combine(repo.Path, "link");
        Directory.CreateSymbolicLink(linkPath, Path.Combine(repo.Path, "a", "b"));

        // Coverage uses the physical spelling while --root uses the symlink.
        var canonicalRoot = (await repo.RunAsync("rev-parse", "--show-toplevel")).Trim();
        var covPath = await CreateCoverageFileAsync(
            Path.Combine(canonicalRoot, "a/b/sub/X.cs"), (2, 0));
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{Guid.NewGuid():N}.md");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "auto",
                null,
                new DirectoryInfo(linkPath),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                80.0,
                null,
                baseRef);

            result.ShouldBe(1);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("| `sub/X.cs` | diff | 1 | 2 | 0.0% |");
            content.ShouldContain("Overall diff coverage**: 0.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Main_WithInheritedGitDirectory_UsesRequestedRepository()
    {
        using var repoA = TemporaryGitRepository.Create();
        await repoA.InitAsync(("src/A.cs", "one\n"));
        await File.WriteAllTextAsync(Path.Combine(repoA.Path, "src/A.cs"), "one\ntwo\n");
        await repoA.RunAsync("add", ".");
        await repoA.RunAsync("commit", "-q", "-m", "change");

        using var repoB = TemporaryGitRepository.Create();
        await repoB.InitAsync(("other.txt", "one\n"));
        await File.WriteAllTextAsync(Path.Combine(repoB.Path, "other.txt"), "one\ntwo\n");
        await repoB.RunAsync("add", ".");
        await repoB.RunAsync("commit", "-q", "-m", "change");

        var covPath = await CreateCoverageFileAsync(
            Path.Combine(repoA.Path, "src/A.cs"), (2, 0));
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{Guid.NewGuid():N}.md");

        var environment = new Dictionary<string, string>
        {
            ["GIT_DIR"] = Path.Combine(repoB.Path, ".git"),
            ["GIT_WORK_TREE"] = repoB.Path
        };

        try
        {
            var (exitCode, _, stderr) = await RunCliAsync(
                repoA.Path,
                environment,
                "-c", covPath,
                "--base", "HEAD~1",
                "--root", repoA.Path,
                "--fail-under", "80",
                "-o", outputPath);

            // The inherited repository location must not replace --root's repo.
            exitCode.ShouldBe(1, stderr);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("| `src/A.cs` | diff | 1 | 2 | 0.0% |");
            content.ShouldContain("Overall diff coverage**: 0.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_ExplicitOpenCoverFormat_ParsesOpenCoverFile()
    {
        var guid = Guid.NewGuid().ToString("N");
        var covPath = await CreateCoverageFileAsync("/repo/src/A.cs", (1, 1), (2, 0));
        var changedPath = Path.Combine(Path.GetTempPath(), $"changed-{guid}.txt");
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{guid}.md");
        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "opencover",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                50.0);

            result.ShouldBe(0);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("src/A.cs");
            content.ShouldContain("50.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task RunAsync_ExplicitCoberturaFormat_ParsesCoberturaFile()
    {
        var guid = Guid.NewGuid().ToString("N");
        var covPath = Path.Combine(Path.GetTempPath(), $"cov-{guid}.xml");
        var changedPath = Path.Combine(Path.GetTempPath(), $"changed-{guid}.txt");
        var outputPath = Path.Combine(Path.GetTempPath(), $"report-{guid}.md");

        await File.WriteAllTextAsync(covPath, """
            <?xml version="1.0" encoding="utf-8"?>
            <coverage version="1.9">
              <packages>
                <package name="App">
                  <classes>
                    <class name="A" filename="/repo/src/A.cs">
                      <lines>
                        <line number="1" hits="1" />
                        <line number="2" hits="0" />
                      </lines>
                    </class>
                  </classes>
                </package>
              </packages>
            </coverage>
            """);

        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var result = await Program.RunAsync(
                [new FileInfo(covPath)],
                "cobertura",
                new FileInfo(changedPath),
                new DirectoryInfo("/repo"),
                "**/*",
                "",
                "Test",
                "markdown",
                new FileInfo(outputPath),
                50.0);

            result.ShouldBe(0);

            var content = await File.ReadAllTextAsync(outputPath);
            content.ShouldContain("src/A.cs");
            content.ShouldContain("50.0%");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
            File.Delete(outputPath);
        }
    }

    [Fact]
    public async Task Main_WithoutOutput_WritesReportToStandardOutput()
    {
        var guid = Guid.NewGuid().ToString("N");
        var covPath = await CreateCoverageFileAsync("/repo/src/A.cs", (1, 1));
        var changedPath = Path.Combine(Path.GetTempPath(), $"changed-{guid}.txt");
        await File.WriteAllTextAsync(changedPath, "src/A.cs");

        try
        {
            var (exitCode, stdout, stderr) = await RunCliAsync(
                Directory.GetCurrentDirectory(),
                "-c", covPath,
                "-f", changedPath,
                "--root", "/repo");

            exitCode.ShouldBe(0, stderr);
            stdout.ShouldContain("src/A.cs");
            stdout.ShouldContain("Overall coverage");
        }
        finally
        {
            File.Delete(covPath);
            File.Delete(changedPath);
        }
    }

    private static Task<(int ExitCode, string Stdout, string Stderr)> RunCliAsync(
        string workingDirectory,
        params string[] arguments)
        => RunCliAsync(workingDirectory, null, arguments);

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunCliAsync(
        string workingDirectory,
        IReadOnlyDictionary<string, string>? environment,
        params string[] arguments)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "dotnet",
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        if (environment is not null)
        {
            foreach (var (key, value) in environment)
                startInfo.Environment[key] = value;
        }

        startInfo.ArgumentList.Add(typeof(Program).Assembly.Location);
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start Cocodif.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await Task.WhenAll(stdoutTask, stderrTask);
        await process.WaitForExitAsync();

        return (process.ExitCode, stdoutTask.Result, stderrTask.Result);
    }

    private static async Task<string> CreateCoverageFileAsync(
        string fullPath,
        params (int Line, int Visits)[] points)
    {
        var path = Path.Combine(Path.GetTempPath(), $"cov-{Guid.NewGuid():N}.xml");

        var document = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement("CoverageSession",
                new XElement("Modules",
                    new XElement("Module",
                        new XElement("Files",
                            new XElement("File",
                                new XAttribute("uid", "1"),
                                new XAttribute("fullPath", fullPath))),
                        new XElement("Classes",
                            new XElement("Class",
                                new XElement("Methods",
                                    new XElement("Method",
                                        new XElement("SequencePoints",
                                            points.Select(p => new XElement("SequencePoint",
                                                new XAttribute("vc", p.Visits),
                                                new XAttribute("fileid", "1"),
                                                new XAttribute("sl", p.Line))))))))))));

        await File.WriteAllTextAsync(path, document.ToString());
        return path;
    }
}
