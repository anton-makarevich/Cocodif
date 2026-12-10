using System.Diagnostics;

namespace Sanet.Cocodif.Services;

public static class GitDiffProvider
{
    /// <summary>
    /// Resolves the repository root for <paramref name="directory"/> while
    /// preserving the caller's textual path representation.
    /// </summary>
    public static async Task<string> GetRepositoryRootAsync(string directory)
    {
        var startInfo = CreateStartInfo(directory);
        startInfo.ArgumentList.Add("rev-parse");
        // --show-cdup keeps the caller's textual path (for example /var instead
        // of /private/var on macOS), so it matches the paths in coverage reports.
        startInfo.ArgumentList.Add("--show-cdup");

        var (exitCode, stdout, stderr) = await RunGitAsync(startInfo);
        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"git rev-parse failed (exit code {exitCode}){FormatError(stderr)}");
        }

        var root = Path.GetFullPath(Path.Combine(directory, stdout.Trim()));
        return Path.TrimEndingDirectorySeparator(root);
    }

    public static async Task<string> GetUnifiedDiffAsync(string repositoryRoot, string baseRef)
    {
        if (string.IsNullOrWhiteSpace(baseRef))
            throw new ArgumentException("A base ref is required.", nameof(baseRef));

        var startInfo = CreateStartInfo(repositoryRoot);
        startInfo.ArgumentList.Add("diff");
        startInfo.ArgumentList.Add("--merge-base");
        startInfo.ArgumentList.Add(baseRef);
        startInfo.ArgumentList.Add("--unified=0");
        startInfo.ArgumentList.Add("--no-color");
        startInfo.ArgumentList.Add("--no-ext-diff");
        startInfo.ArgumentList.Add("--no-textconv");
        // Pin the prefixes so UnifiedDiffParser's a/ and b/ handling does not
        // depend on the repository's diff.noprefix/diff.srcPrefix/diff.dstPrefix.
        startInfo.ArgumentList.Add("--src-prefix=a/");
        startInfo.ArgumentList.Add("--dst-prefix=b/");
        // Paths are always repository-relative. Callers align coverage
        // normalization to the repository root via GetRepositoryRootAsync.
        startInfo.ArgumentList.Add("HEAD");

        var (exitCode, stdout, stderr) = await RunGitAsync(startInfo);
        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"git diff failed (exit code {exitCode}){FormatError(stderr)}");
        }

        return stdout;
    }

    private static ProcessStartInfo CreateStartInfo(string directory)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(directory);
        return startInfo;
    }

    private static async Task<(int ExitCode, string Stdout, string Stderr)> RunGitAsync(
        ProcessStartInfo startInfo)
    {
        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start git.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await Task.WhenAll(stdoutTask, stderrTask);
        await process.WaitForExitAsync();

        return (process.ExitCode, stdoutTask.Result, stderrTask.Result);
    }

    private static string FormatError(string stderr)
    {
        var message = stderr.Trim();
        return message.Length > 0 ? $": {message}" : ".";
    }
}
