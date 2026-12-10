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
}
