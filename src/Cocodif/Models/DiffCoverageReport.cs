namespace Sanet.Cocodif.Models;

public class DiffCoverageReport
{
    public string Title { get; set; } = "Coverage Report";
    public List<FileCoverageInfo> Files { get; set; } = [];
    public int TotalUncoveredLines => Files.Sum(f => f.UncoveredChangedCount);
    public int TotalChangedLines => Files.Sum(f => f.TotalChangedLines);
    public double TotalCoveragePercent => TotalChangedLines > 0
        ? (1.0 - (double)TotalUncoveredLines / TotalChangedLines) * 100.0
        : 100.0;
    public int FilesChecked => Files.Count;
    public int FilesWithGaps => Files.Count(f => f.UncoveredChangedCount > 0);

    public bool IsDiffScoped => Files.Count > 0 && Files.All(f => f.Scope == CoverageScope.Diff);
    public bool HasWholeFileFallback => Files.Any(f => f.Scope == CoverageScope.WholeFile);

    /// <summary>
    /// Human-readable description of the report's coverage scope.
    /// </summary>
    public string ScopeDescription => Files.Count == 0
        ? "none"
        : IsDiffScoped
            ? "diff"
            : HasWholeFileFallback
                ? Files.Any(f => f.Scope == CoverageScope.Diff) ? "mixed" : "whole file"
                : "diff";

    /// <summary>
    /// Label for the report's overall coverage line.
    /// </summary>
    public string OverallCoverageLabel => Files.Count == 0
        ? "Overall coverage (no matching files)"
        : IsDiffScoped
            ? "Overall diff coverage"
            : HasWholeFileFallback
                ? Files.Any(f => f.Scope == CoverageScope.Diff)
                    ? "Overall coverage (mixed diff/whole-file scope)"
                    : "Overall coverage (whole file — no diff data)"
                : "Overall diff coverage";
}
