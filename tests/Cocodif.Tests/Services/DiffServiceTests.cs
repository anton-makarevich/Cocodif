using Sanet.Cocodif.Models;
using Sanet.Cocodif.Services;
using Shouldly;
using Xunit;

namespace Sanet.Cocodif.Tests.Services;

public class DiffServiceTests
{
    [Fact]
    public void ComputeDiffCoverage_FiltersToChangedFilesOnly()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([1, 2], [3]),
            ["src/B.cs"] = ([1], [2])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "src/A.cs" };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test");

        report.Files.Count.ShouldBe(1);
        report.Files[0].RelativePath.ShouldBe("src/A.cs");
    }

    [Fact]
    public void ComputeDiffCoverage_AppliesIncludeGlob()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([1], [2]),
            ["tests/B.cs"] = ([1], [2])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "src/A.cs", "tests/B.cs" };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "src/**", "", "Test");

        report.Files.Count.ShouldBe(1);
        report.Files[0].RelativePath.ShouldBe("src/A.cs");
    }

    [Fact]
    public void ComputeDiffCoverage_AppliesExcludeGlob()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([1], [2]),
            ["src/obj/B.cs"] = ([1], [2])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "src/A.cs", "src/obj/B.cs" };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "**/obj/**", "Test");

        report.Files.Count.ShouldBe(1);
        report.Files[0].RelativePath.ShouldBe("src/A.cs");
    }

    [Fact]
    public void ComputeDiffCoverage_EmptyChangedFiles_ReturnsEmptyReport()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([1], [2])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test");

        report.Files.ShouldBeEmpty();
        report.TotalCoveragePercent.ShouldBe(100.0);
    }

    [Fact]
    public void ComputeDiffCoverage_WithoutChangedLines_FallsBackToWholeFile()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([1, 2, 3, 4], [5, 6])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "src/A.cs" };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test");

        report.Files.Count.ShouldBe(1);
        var file = report.Files[0];
        file.Scope.ShouldBe(CoverageScope.WholeFile);
        file.UncoveredChangedCount.ShouldBe(2);
        file.TotalChangedLines.ShouldBe(6);
        file.CoveragePercent.ShouldBe(66.7, 1);
        report.OverallCoverageLabel.ShouldBe("Overall coverage (whole file — no diff data)");
    }

    [Fact]
    public void ComputeDiffCoverage_WithChangedLines_ComputesPatchCoverage()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            // Line 5 is uncovered, but it is pre-existing and not part of the diff.
            ["src/A.cs"] = ([10], [5])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "src/A.cs" };
        var changedLines = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["src/A.cs"] = [10]
        };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test", changedLines);

        var file = report.Files.ShouldHaveSingleItem();
        file.Scope.ShouldBe(CoverageScope.Diff);
        file.ChangedLines.ShouldBe([10]);
        file.UncoveredChangedCount.ShouldBe(0);
        file.TotalChangedLines.ShouldBe(1);
        file.CoveragePercent.ShouldBe(100.0);
        report.TotalCoveragePercent.ShouldBe(100.0);
    }

    [Fact]
    public void ComputeDiffCoverage_WithChangedLines_UncoveredLinesAreRestrictedToDiff()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([10], [5, 11])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "src/A.cs" };
        var changedLines = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["src/A.cs"] = [10, 11]
        };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test", changedLines);

        var file = report.Files.ShouldHaveSingleItem();
        file.UncoveredChangedCount.ShouldBe(1);
        file.TotalChangedLines.ShouldBe(2);
        file.CoveragePercent.ShouldBe(50.0);
        file.UncoveredLinesInScope.ShouldBe([11]);
    }

    [Fact]
    public void ComputeDiffCoverage_WithChangedLines_IgnoresNonInstrumentedChangedLines()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([10], [])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "src/A.cs" };
        var changedLines = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase)
        {
            // 11 is a comment/blank line with no coverage instrumentation.
            ["src/A.cs"] = [10, 11]
        };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test", changedLines);

        var file = report.Files.ShouldHaveSingleItem();
        file.TotalChangedLines.ShouldBe(1);
        file.CoveragePercent.ShouldBe(100.0);
    }

    [Fact]
    public void ComputeDiffCoverage_DiffWithoutInstrumentedChanges_Reports100Percent()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([10], [11])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "src/A.cs" };
        var changedLines = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase)
        {
            // Pure deletion: no new-side lines.
            ["src/A.cs"] = []
        };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test", changedLines);

        var file = report.Files.ShouldHaveSingleItem();
        file.Scope.ShouldBe(CoverageScope.Diff);
        file.TotalChangedLines.ShouldBe(0);
        file.CoveragePercent.ShouldBe(100.0);
    }

    [Fact]
    public void ComputeDiffCoverage_MixedDiffAndFallback_MarksScopesPerFile()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([1], [2]),
            ["src/B.cs"] = ([1], [2])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "src/A.cs", "src/B.cs" };
        var changedLines = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["src/A.cs"] = [1]
        };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test", changedLines);

        report.Files.Single(f => f.RelativePath == "src/A.cs").Scope.ShouldBe(CoverageScope.Diff);
        report.Files.Single(f => f.RelativePath == "src/B.cs").Scope.ShouldBe(CoverageScope.WholeFile);
        report.ScopeDescription.ShouldBe("mixed");
    }

    [Fact]
    public void ComputeDiffCoverage_OverallPatchMetrics()
    {
        var merged = new Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)>
        {
            ["src/A.cs"] = ([1, 2, 3, 4], [5]),
            ["src/B.cs"] = ([1, 2], [3, 4, 5])
        };
        var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "src/A.cs", "src/B.cs" };
        var changedLines = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["src/A.cs"] = [1, 5],
            ["src/B.cs"] = [1, 3, 5]
        };

        var report = DiffService.ComputeDiffCoverage(
            merged, changedFiles, "**/*", "", "Test", changedLines);

        report.FilesChecked.ShouldBe(2);
        report.FilesWithGaps.ShouldBe(2);
        report.TotalUncoveredLines.ShouldBe(3);
        report.TotalChangedLines.ShouldBe(5);
        report.TotalCoveragePercent.ShouldBe(40.0, 1);
    }
}
