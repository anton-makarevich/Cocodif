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
    {
        var full = NormalizeSeparators(Path.GetFullPath(path));

        foreach (var root in _roots)
        {
            var prefix = root.EndsWith('/') ? root : root + "/";
            if (full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return full[prefix.Length..];
        }

        return Path.GetFileName(full);
    }

    private static string NormalizeRoot(string root)
    {
        var full = NormalizeSeparators(Path.GetFullPath(root)).TrimEnd('/');
        return full.Length == 0 ? "/" : full;
    }

    private static string NormalizeSeparators(string path)
        => path.Replace('\\', '/');
}
