using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Sanet.Cocodif.Services;

/// <summary>
/// Parses a unified diff (as produced by <c>git diff --unified=0</c>) into the
/// set of added/modified lines on the new-file side, keyed by repo-relative path.
/// </summary>
public static partial class UnifiedDiffParser
{
    private static readonly Regex HunkHeader = new(
        @"^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@",
        RegexOptions.Compiled);

    public static Dictionary<string, SortedSet<int>> Parse(string diffText)
    {
        var result = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(diffText))
            return result;

        var lines = diffText.Split('\n');
        string? currentPath = null;

        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].TrimEnd('\r');

            if (line.StartsWith("+++ ", StringComparison.Ordinal))
            {
                var path = ParsePath(line[4..]);
                currentPath = path is null ? null : NormalizePath(path);
                if (currentPath is not null && !result.ContainsKey(currentPath))
                    result[currentPath] = [];
                continue;
            }

            if (currentPath is null || !line.StartsWith("@@ ", StringComparison.Ordinal))
                continue;

            var match = HunkHeader.Match(line);
            if (!match.Success)
                continue;

            var oldRemaining = match.Groups[2].Success
                ? int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)
                : 1;
            var newLine = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
            var newRemaining = match.Groups[4].Success
                ? int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture)
                : 1;

            var changedLines = result[currentPath];
            var j = i + 1;

            while (j < lines.Length && (oldRemaining > 0 || newRemaining > 0))
            {
                var body = lines[j].TrimEnd('\r');

                // "\ No newline at end of file" is metadata, not a hunk line.
                if (body.StartsWith('\\'))
                {
                    j++;
                    continue;
                }

                if (body.Length == 0)
                    break;

                switch (body[0])
                {
                    case '+':
                        changedLines.Add(newLine);
                        newLine++;
                        newRemaining--;
                        break;
                    case '-':
                        oldRemaining--;
                        break;
                    case ' ':
                        newLine++;
                        newRemaining--;
                        oldRemaining--;
                        break;
                    default:
                        goto HunkComplete;
                }

                j++;
            }

            HunkComplete:
                i = j - 1;
        }

        return result;
    }

    private static string? ParsePath(string raw)
    {
        // Do not trim the whole value: trailing spaces are part of unquoted
        // filenames. Only the tab-delimited suffix is removed below.
        var value = raw;

        if (value.StartsWith('"'))
        {
            var closingQuote = FindClosingQuote(value);
            if (closingQuote > 0)
                value = UnescapeQuoted(value[1..closingQuote]);
        }
        else
        {
            var tab = value.IndexOf('\t');
            if (tab >= 0)
                value = value[..tab];
        }

        if (value == "/dev/null")
            return null;

        if (value.StartsWith("b/", StringComparison.Ordinal) ||
            value.StartsWith("a/", StringComparison.Ordinal))
        {
            value = value[2..];
        }

        return value;
    }

    private static int FindClosingQuote(string value)
    {
        for (var i = value.Length - 1; i > 0; i--)
        {
            if (value[i] != '"')
                continue;

            // A quote is only escaped by an odd number of preceding backslashes;
            // two backslashes represent one literal backslash before the quote.
            var backslashes = 0;
            for (var j = i - 1; j >= 0 && value[j] == '\\'; j--)
                backslashes++;

            if (backslashes % 2 == 0)
                return i;
        }

        return -1;
    }

    private static string UnescapeQuoted(string value)
    {
        // Git quotes non-ASCII paths as octal-encoded UTF-8 bytes, so collect
        // bytes first and decode the whole path as UTF-8 at the end.
        var bytes = new List<byte>(value.Length);
        var index = 0;

        while (index < value.Length)
        {
            if (value[index] != '\\')
            {
                // Encode contiguous literal text as a whole so surrogate pairs
                // (for example emoji) become valid UTF-8 instead of replacement
                // characters.
                var start = index;
                while (index < value.Length && value[index] != '\\')
                    index++;

                bytes.AddRange(Encoding.UTF8.GetBytes(value[start..index]));
                continue;
            }

            if (index + 1 >= value.Length)
            {
                // A trailing lone backslash is literal.
                bytes.Add((byte)'\\');
                index++;
                continue;
            }

            var escaped = value[index + 1];
            index += 2;

            switch (escaped)
            {
                case 't':
                    bytes.Add((byte)'\t');
                    break;
                case 'n':
                    bytes.Add((byte)'\n');
                    break;
                case 'r':
                    bytes.Add((byte)'\r');
                    break;
                case 'a':
                    bytes.Add((byte)'\a');
                    break;
                case 'b':
                    bytes.Add((byte)'\b');
                    break;
                case 'f':
                    bytes.Add((byte)'\f');
                    break;
                case 'v':
                    bytes.Add((byte)'\v');
                    break;
                case '"':
                    bytes.Add((byte)'"');
                    break;
                case '\\':
                    bytes.Add((byte)'\\');
                    break;
                case >= '0' and <= '7':
                    var octal = escaped - '0';
                    var digits = 1;
                    while (digits < 3 && index < value.Length &&
                           value[index] is >= '0' and <= '7')
                    {
                        octal = (octal * 8) + (value[index] - '0');
                        index++;
                        digits++;
                    }

                    bytes.Add((byte)octal);
                    break;
                default:
                    bytes.AddRange(Encoding.UTF8.GetBytes(escaped.ToString()));
                    break;
            }
        }

        return Encoding.UTF8.GetString(bytes.ToArray());
    }

    private static string NormalizePath(string path)
    {
        var normalized = path.Replace('\\', '/');
        if (normalized.StartsWith("./", StringComparison.Ordinal))
            normalized = normalized[2..];

        return normalized.TrimStart('/');
    }
}
