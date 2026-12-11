using Sanet.Cocodif.Models;
using Shouldly;
using Xunit;

namespace Sanet.Cocodif.Tests.Models;

public class DiffCoverageReportTests
{
    [Fact]
    public void EmptyReport_IsNotDiffScoped()
    {
        var report = new DiffCoverageReport();

        report.Files.ShouldBeEmpty();
        report.IsDiffScoped.ShouldBeFalse();
        report.HasWholeFileFallback.ShouldBeFalse();
        report.ScopeDescription.ShouldBe("none");
        report.OverallCoverageLabel.ShouldBe("Overall coverage (no matching files)");
    }

    [Fact]
    public void AllDiffScopedFiles_UseDiffLabels()
    {
        var report = new DiffCoverageReport
        {
            Files =
            [
                new()
                {
                    RelativePath = "src/A.cs",
                    CoveredLines = [1],
                    Scope = CoverageScope.Diff
                }
            ]
        };

        report.IsDiffScoped.ShouldBeTrue();
        report.HasWholeFileFallback.ShouldBeFalse();
        report.ScopeDescription.ShouldBe("diff");
        report.OverallCoverageLabel.ShouldBe("Overall diff coverage");
    }

    [Fact]
    public void AllWholeFileScopedFiles_UseWholeFileLabelsAndMetrics()
    {
        var report = new DiffCoverageReport
        {
            Files =
            [
                new()
                {
                    RelativePath = "src/A.cs",
                    CoveredLines = [1],
                    UncoveredLines = [2],
                    Scope = CoverageScope.WholeFile
                }
            ]
        };

        report.IsDiffScoped.ShouldBeFalse();
        report.HasWholeFileFallback.ShouldBeTrue();
        report.ScopeDescription.ShouldBe("whole file");
        report.OverallCoverageLabel.ShouldBe("Overall coverage (whole file — no diff data)");
        report.FilesChecked.ShouldBe(1);
        report.FilesWithGaps.ShouldBe(1);
        report.TotalChangedLines.ShouldBe(2);
        report.TotalUncoveredLines.ShouldBe(1);
        report.TotalCoveragePercent.ShouldBe(50.0);
    }

    [Fact]
    public void MixedDiffAndWholeFileFiles_UseMixedLabels()
    {
        var report = new DiffCoverageReport
        {
            Files =
            [
                new()
                {
                    RelativePath = "src/A.cs",
                    CoveredLines = [1],
                    UncoveredLines = [2],
                    ChangedLines = [1, 2],
                    Scope = CoverageScope.Diff
                },
                new()
                {
                    RelativePath = "src/B.cs",
                    CoveredLines = [1],
                    UncoveredLines = [2],
                    Scope = CoverageScope.WholeFile
                }
            ]
        };

        report.IsDiffScoped.ShouldBeFalse();
        report.HasWholeFileFallback.ShouldBeTrue();
        report.ScopeDescription.ShouldBe("mixed");
        report.OverallCoverageLabel.ShouldBe("Overall coverage (mixed diff/whole-file scope)");
        report.FilesChecked.ShouldBe(2);
        report.FilesWithGaps.ShouldBe(2);
        report.TotalChangedLines.ShouldBe(4);
        report.TotalUncoveredLines.ShouldBe(2);
        report.TotalCoveragePercent.ShouldBe(50.0);
    }
}
