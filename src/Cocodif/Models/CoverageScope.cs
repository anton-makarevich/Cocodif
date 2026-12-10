namespace Sanet.Cocodif.Models;

/// <summary>
/// Describes which lines a <see cref="FileCoverageInfo"/> report entry covers.
/// </summary>
public enum CoverageScope
{
    /// <summary>No hunk data was available; metrics describe the whole file.</summary>
    WholeFile,

    /// <summary>Metrics describe only the lines added/modified by the diff.</summary>
    Diff
}
