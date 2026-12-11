namespace Sanet.Cocodif.Models;

public class FileCoverageInfo
{
    public required string RelativePath { get; init; }
    public SortedSet<int> CoveredLines { get; set; } = [];
    public SortedSet<int> UncoveredLines { get; set; } = [];

    /// <summary>
    /// Lines added/modified by the diff on the new-file side. Only populated when
    /// diff hunk data is available (see <see cref="Scope"/>).
    /// </summary>
    public SortedSet<int> ChangedLines { get; set; } = [];

    /// <summary>
    /// Whether metrics describe the diff only or fall back to the whole file.
    /// </summary>
    public CoverageScope Scope { get; set; } = CoverageScope.WholeFile;

    /// <summary>
    /// Uncovered instrumented lines within the reported scope.
    /// </summary>
    public IEnumerable<int> UncoveredLinesInScope => Scope == CoverageScope.Diff
        ? UncoveredLines.Intersect(ChangedLines)
        : UncoveredLines;

    public int UncoveredChangedCount => Scope == CoverageScope.Diff
        ? UncoveredLines.Intersect(ChangedLines).Count()
        : UncoveredLines.Count;

    /// <summary>
    /// Instrumented lines in the reported scope. Changed lines without coverage
    /// instrumentation (comments, whitespace, compiler-generated lines) are not
    /// counted, matching patch-coverage semantics.
    /// </summary>
    public int TotalChangedLines => Scope == CoverageScope.Diff
        ? ChangedLines.Intersect(CoveredLines).Count() +
          ChangedLines.Intersect(UncoveredLines).Count()
        : CoveredLines.Count + UncoveredLines.Count;

    public double CoveragePercent => TotalChangedLines > 0
        ? (1.0 - (double)UncoveredChangedCount / TotalChangedLines) * 100.0
        : 100.0;
}
