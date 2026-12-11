using System.Diagnostics;

namespace Sanet.Cocodif.Services;

public static class GitDiffProvider
{
    /// <summary>
    /// Resolves the physical repository root containing
    /// <paramref name="directory"/>.
    /// </summary>
    public static async Task<string> GetRepositoryRootAsync(string directory)
    {
        var startInfo = CreateStartInfo(directory);
        startInfo.ArgumentList.Add("rev-parse");
        startInfo.ArgumentList.Add("--show-toplevel");

        var (exitCode, stdout, stderr) = await RunGitAsync(startInfo);
        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"git rev-parse failed (exit code {exitCode}){FormatError(stderr)}");
        }

        return Path.TrimEndingDirectorySeparator(
            Path.GetFullPath(stdout.TrimEnd('\r', '\n')));
    }

    /// <summary>
    /// Returns the physical path of <paramref name="directory"/> relative to
    /// the repository root (for example <c>src/</c>), or an empty string when
    /// the directory is the root itself.
    /// </summary>
    public static async Task<string> GetRepositoryPrefixAsync(string directory)
    {
        var startInfo = CreateStartInfo(directory);
        startInfo.ArgumentList.Add("rev-parse");
        startInfo.ArgumentList.Add("--show-prefix");

        var (exitCode, stdout, stderr) = await RunGitAsync(startInfo);
        if (exitCode != 0)
        {
            throw new InvalidOperationException(
                $"git rev-parse failed (exit code {exitCode}){FormatError(stderr)}");
        }

        return stdout.TrimEnd('\r', '\n');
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

        // -C does not override repository-location variables inherited from the
        // parent process; remove them so Git always uses the requested directory.
        startInfo.Environment.Remove("GIT_DIR");
        startInfo.Environment.Remove("GIT_WORK_TREE");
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
