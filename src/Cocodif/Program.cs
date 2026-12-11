using System.CommandLine;
using System.Xml.Linq;
using Sanet.Cocodif.Parsers;
using Sanet.Cocodif.Reporters;
using Sanet.Cocodif.Services;

namespace Sanet.Cocodif;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var coverageOption = new Option<FileInfo[]>("--coverage", "-c")
        {
            Description = "Path(s) to coverage XML file(s) (OpenCover or Cobertura)"
        };

        var formatOption = new Option<string>("--format")
        {
            Description = "Coverage format: opencover, cobertura, or auto",
            DefaultValueFactory = _ => "auto"
        };

        var changedFilesOption = new Option<FileInfo?>("--changed-files", "-f")
        {
            Description = "Path to file containing list of changed files (one per line). Coverage falls back to whole-file scope when no diff is supplied."
        };

        var diffOption = new Option<FileInfo?>("--diff")
        {
            Description = "Path to a unified diff file (for example `git diff --unified=0`) used to compute line-level patch coverage"
        };

        var baseOption = new Option<string?>("--base")
        {
            Description = "Git ref to diff against; runs `git diff --merge-base <ref> HEAD` and covers committed changes only (uncommitted edits are excluded)"
        };

        var rootOption = new Option<DirectoryInfo?>("--root")
        {
            Description = "Root for normalizing absolute coverage paths and for rebasing --base diff paths"
        };

        var includeOption = new Option<string>("--include")
        {
            Description = "Glob pattern for files to include",
            DefaultValueFactory = _ => "**/*"
        };

        var excludeOption = new Option<string>("--exclude")
        {
            Description = "Glob pattern for files to exclude",
            DefaultValueFactory = _ => "**/obj/**,**/bin/**"
        };

        var titleOption = new Option<string>("--title")
        {
            Description = "Report title",
            DefaultValueFactory = _ => "Coverage Report"
        };

        var outputFormatOption = new Option<string>("--output-format")
        {
            Description = "Output format: markdown, json, or both",
            DefaultValueFactory = _ => "markdown"
        };

        var outputOption = new Option<FileInfo?>("--output", "-o")
        {
            Description = "Output file path(s)"
        };

        var failUnderOption = new Option<double?>("--fail-under")
        {
            Description = "Fail (exit code 1) if overall diff coverage is below this percentage"
        };

        var rootCommand = new RootCommand(
            "Diff-coverage reporter — parses coverage XML and reports coverage on changed files")
        {
            coverageOption, formatOption, changedFilesOption, diffOption, baseOption, rootOption,
            includeOption, excludeOption, titleOption, outputFormatOption,
            outputOption, failUnderOption
        };

        rootCommand.SetAction(async (parseResult, _) =>
        {
            var coverageFiles = parseResult.GetValue(coverageOption)!;
            var format = parseResult.GetValue(formatOption)!;
            var changedFilesPath = parseResult.GetValue(changedFilesOption);
            var diffPath = parseResult.GetValue(diffOption);
            var baseRef = parseResult.GetValue(baseOption);
            var root = parseResult.GetValue(rootOption);
            var include = parseResult.GetValue(includeOption)!;
            var exclude = parseResult.GetValue(excludeOption)!;
            var title = parseResult.GetValue(titleOption)!;
            var outputFormat = parseResult.GetValue(outputFormatOption)!;
            var output = parseResult.GetValue(outputOption);
            var failUnder = parseResult.GetValue(failUnderOption);

            return await RunAsync(
                coverageFiles, format, changedFilesPath, root,
                include, exclude, title, outputFormat, output, failUnder,
                diffPath, baseRef);
        });

        var parseResult = rootCommand.Parse(args);
        return await parseResult.InvokeAsync();
    }

    internal static async Task<int> RunAsync(
        FileInfo[] coverageFiles,
        string format,
        FileInfo? changedFilesPath,
        DirectoryInfo? root,
        string include,
        string exclude,
        string title,
        string outputFormat,
        FileInfo? output,
        double? failUnder,
        FileInfo? diffPath = null,
        string? baseRef = null)
    {
        try
        {
            if (diffPath is not null && !string.IsNullOrWhiteSpace(baseRef))
            {
                await Console.Error.WriteLineAsync("Error: Use either --diff or --base, not both.");
                return 2;
            }

            var coverageFormat = ParseFormat(format);
            var requestedRoot = root?.FullName;
            string? gitRoot = null;
            string? physicalRoot = null;
            if (!string.IsNullOrWhiteSpace(baseRef))
            {
                // Git works with physical paths. Resolve the repository root and
                // the physical form of the requested root so the repository-wide
                // diff can be rebased onto it while keeping rename detection.
                gitRoot = await GitDiffProvider.GetRepositoryRootAsync(
                    requestedRoot ?? Directory.GetCurrentDirectory());

                if (requestedRoot is not null)
                {
                    var prefix = await GitDiffProvider.GetRepositoryPrefixAsync(requestedRoot);
                    physicalRoot = Path.TrimEndingDirectorySeparator(
                        Path.GetFullPath(Path.Combine(gitRoot, prefix)));
                }
            }

            // Keep the requested spelling for coverage normalization; accept the
            // physical alias too, since coverage paths may use either spelling.
            var repoRoot = requestedRoot ?? gitRoot ?? Directory.GetCurrentDirectory();
            var normalizer = new PathNormalizer(repoRoot, physicalRoot);
            var merger = new CoverageMerger();

            foreach (var file in coverageFiles)
            {
                if (!file.Exists)
                {
                    await Console.Error.WriteLineAsync($"Error: Coverage file not found: {file.FullName}");
                    return 3;
                }

                var doc = XDocument.Load(file.FullName);
                var parser = ParserFactory.Create(coverageFormat, doc);
                var data = parser.Parse(doc);
                merger.Add(data, normalizer);
            }

            IReadOnlyDictionary<string, SortedSet<int>>? changedLinesByFile = null;

            if (diffPath is not null)
            {
                if (!diffPath.Exists)
                {
                    await Console.Error.WriteLineAsync($"Error: Diff file not found: {diffPath.FullName}");
                    return 3;
                }

                var diffText = await File.ReadAllTextAsync(diffPath.FullName);
                changedLinesByFile = UnifiedDiffParser.Parse(diffText);
            }
            else if (gitRoot is not null)
            {
                var diffText = await GitDiffProvider.GetUnifiedDiffAsync(gitRoot, baseRef!);
                changedLinesByFile = RebaseDiffPaths(
                    UnifiedDiffParser.Parse(diffText), gitRoot, physicalRoot ?? gitRoot);
            }

            var changedFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (changedFilesPath is not null)
            {
                if (!changedFilesPath.Exists)
                {
                    await Console.Error.WriteLineAsync($"Error: Changed files list not found: {changedFilesPath.FullName}");
                    return 3;
                }

                var changedFileLines = await File.ReadAllLinesAsync(changedFilesPath.FullName);
                foreach (var line in changedFileLines.Where(l => !string.IsNullOrWhiteSpace(l)))
                    changedFiles.Add(line.Trim());
            }
            else if (changedLinesByFile is null)
            {
                await Console.Error.WriteLineAsync(
                    "Error: Provide --changed-files, --diff, or --base so changed files can be determined.");
                return 2;
            }

            // A unified diff also tells us which files changed, so --diff/--base
            // can be used without a separate --changed-files list.
            if (changedLinesByFile is not null)
                changedFiles.UnionWith(changedLinesByFile.Keys);

            var merged = merger.GetMerged();

            var report = DiffService.ComputeDiffCoverage(
                merged, changedFiles, include, exclude, title, changedLinesByFile);

            var reporters = new List<IReporter>();
            if (outputFormat.Equals("json", StringComparison.OrdinalIgnoreCase) ||
                outputFormat.Equals("both", StringComparison.OrdinalIgnoreCase))
            {
                reporters.Add(new JsonReporter());
            }
            if (outputFormat.Equals("markdown", StringComparison.OrdinalIgnoreCase) ||
                outputFormat.Equals("both", StringComparison.OrdinalIgnoreCase))
            {
                reporters.Add(new MarkdownReporter(title));
            }

            if (reporters.Count == 0)
            {
                await Console.Error.WriteLineAsync("Error: Invalid output format. Use markdown, json, or both.");
                return 2;
            }

            foreach (var reporter in reporters)
            {
                var content = reporter.Generate(report);

                if (output != null)
                {
                    var ext = reporter is JsonReporter ? ".json" : ".md";
                    var outputPath = reporters.Count > 1
                        ? Path.ChangeExtension(output.FullName, ext)
                        : output.FullName;

                    await File.WriteAllTextAsync(outputPath, content);
                    await Console.Error.WriteLineAsync($"Report written to: {outputPath}");
                }
                else
                {
                    Console.Write(content);
                }
            }

            if (failUnder.HasValue && report.TotalCoveragePercent < failUnder.Value)
            {
                await Console.Error.WriteLineAsync(
                    $"Coverage {report.TotalCoveragePercent:F1}% is below threshold {failUnder.Value:F1}%");
                return 1;
            }

            return 0;
        }
        catch (ArgumentException ex)
        {
            await Console.Error.WriteLineAsync($"Error: {ex.Message}");
            return 2;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            await Console.Error.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    }

    /// <summary>
    /// Rebases repository-relative diff paths onto the root used for coverage
    /// normalization, dropping files outside that root.
    /// </summary>
    private static Dictionary<string, SortedSet<int>> RebaseDiffPaths(
        Dictionary<string, SortedSet<int>> changedLines,
        string gitRoot,
        string normalizationRoot)
    {
        var gitRootFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(gitRoot));
        var rootFull = Path.TrimEndingDirectorySeparator(Path.GetFullPath(normalizationRoot));

        if (string.Equals(gitRootFull, rootFull, StringComparison.OrdinalIgnoreCase))
            return changedLines;

        var prefix = rootFull + Path.DirectorySeparatorChar;
        var rebased = new Dictionary<string, SortedSet<int>>(StringComparer.OrdinalIgnoreCase);

        foreach (var (path, lines) in changedLines)
        {
            var absolute = Path.GetFullPath(Path.Combine(gitRootFull, path));
            if (!absolute.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                continue;

            var relative = absolute[prefix.Length..].Replace('\\', '/');
            rebased[relative] = lines;
        }

        return rebased;
    }

    private static CoverageFormat ParseFormat(string format) =>
        format.ToLowerInvariant() switch
        {
            "opencover" => CoverageFormat.OpenCover,
            "cobertura" => CoverageFormat.Cobertura,
            "auto" => CoverageFormat.Auto,
            _ => throw new ArgumentException($"Invalid format '{format}'. Use opencover, cobertura, or auto.")
        };
}
