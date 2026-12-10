using System.Diagnostics;

namespace Sanet.Cocodif.Services;

public static class GitDiffProvider
{
    public static async Task<string> GetUnifiedDiffAsync(string repositoryRoot, string baseRef)
    {
        if (string.IsNullOrWhiteSpace(baseRef))
            throw new ArgumentException("A base ref is required.", nameof(baseRef));

        var startInfo = new ProcessStartInfo
        {
            FileName = "git",
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        startInfo.ArgumentList.Add("-C");
        startInfo.ArgumentList.Add(repositoryRoot);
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
        // Emit paths relative to the root used for coverage normalization, so
        // running from a subdirectory without --root still matches file keys.
        startInfo.ArgumentList.Add("--relative");
        startInfo.ArgumentList.Add("HEAD");

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start git.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await Task.WhenAll(stdoutTask, stderrTask);
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            var stderr = stderrTask.Result.Trim();
            throw new InvalidOperationException(
                $"git diff failed (exit code {process.ExitCode}){(!string.IsNullOrEmpty(stderr) ? $": {stderr}" : ".")}");
        }

        return stdoutTask.Result;
    }
}
