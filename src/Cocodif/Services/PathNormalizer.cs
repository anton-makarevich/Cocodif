namespace Sanet.Cocodif.Services;

public class PathNormalizer
{
    private readonly string[] _roots;

    public PathNormalizer(string root)
        : this(root, null)
    {
    }

    /// <summary>
    /// Creates a normalizer that accepts more than one spelling of the same
    /// root, for example a requested symlink path and its physical target.
    /// </summary>
    public PathNormalizer(string root, string? alternateRoot)
    {
        _roots = new[] { root, alternateRoot }
            .OfType<string>()
            .Where(candidate => !string.IsNullOrWhiteSpace(candidate))
            .Select(candidate => NormalizeRoot(candidate))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public string Normalize(string path)
        => TryNormalize(path, out var relativePath)
            ? relativePath
            : Path.GetFileName(NormalizeSeparators(Path.GetFullPath(path)));

    /// <summary>
    /// Normalizes <paramref name="path"/> when it is inside one of the accepted
    /// roots. Out-of-root paths are reported as not normalized so callers can
    /// keep them out of merge keys that belong to in-root files.
    /// </summary>
    public bool TryNormalize(string path, out string relativePath)
    {
        var full = NormalizeSeparators(Path.GetFullPath(path));

        foreach (var root in _roots)
        {
            var prefix = root.EndsWith('/') ? root : root + "/";
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                relativePath = full[prefix.Length..];
                return true;
            }
        }

        relativePath = string.Empty;
        return false;
    }

    private static string NormalizeRoot(string root)
    {
        var full = NormalizeSeparators(Path.GetFullPath(root)).TrimEnd('/');
        return full.Length == 0 ? "/" : full;
    }

    private static string NormalizeSeparators(string path)
        => path.Replace('\\', '/');
}
