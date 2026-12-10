using Sanet.Cocodif.Models;

namespace Sanet.Cocodif.Services;

public static class DiffService
{
    public static DiffCoverageReport ComputeDiffCoverage(
        Dictionary<string, (SortedSet<int> Covered, SortedSet<int> Uncovered)> mergedCoverage,
        HashSet<string> changedFiles,
        string includePattern,
        string excludePattern,
        string title,
        IReadOnlyDictionary<string, SortedSet<int>>? changedLines = null)
    {
        var report = new DiffCoverageReport { Title = title };

        foreach (var (relativePath, (covered, uncovered)) in mergedCoverage)
        {
            if (!changedFiles.Contains(relativePath))
                continue;

            if (!GlobMatcher.Matches(relativePath, includePattern))
                continue;

            if (GlobMatcher.IsExcluded(relativePath, excludePattern))
                continue;

            SortedSet<int>? diffLines = null;
            var hasDiffData = changedLines is not null &&
                              changedLines.TryGetValue(relativePath, out diffLines);

            var info = new FileCoverageInfo
            {
                RelativePath = relativePath,
                CoveredLines = covered,
                UncoveredLines = uncovered,
                Scope = hasDiffData ? CoverageScope.Diff : CoverageScope.WholeFile,
                ChangedLines = hasDiffData ? new SortedSet<int>(diffLines!) : []
            };

            report.Files.Add(info);
        }

        return report;
    }
}
