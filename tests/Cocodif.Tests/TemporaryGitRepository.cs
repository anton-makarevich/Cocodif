using System.Diagnostics;

namespace Sanet.Cocodif.Tests;

/// <summary>
/// Creates an isolated, disposable git repository in the temp directory.
/// </summary>
internal sealed class TemporaryGitRepository : IDisposable
{
    private TemporaryGitRepository(string path) => Path = path;

    public string Path { get; }

    public static TemporaryGitRepository Create()
    {
        var path = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(),
            $"cocodif-git-{Guid.NewGuid():N}");
        Directory.CreateDirectory(path);
        return new TemporaryGitRepository(path);
    }

    public async Task<string> RunAsync(params string[] arguments)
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
        startInfo.ArgumentList.Add(Path);

        // -C does not override repository-location variables inherited from the
        // parent process; remove them so the helper always targets this repo.
        startInfo.Environment.Remove("GIT_DIR");
        startInfo.Environment.Remove("GIT_WORK_TREE");
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Failed to start git.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync();
        var stderrTask = process.StandardError.ReadToEndAsync();
        await Task.WhenAll(stdoutTask, stderrTask);
        await process.WaitForExitAsync();

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"git {string.Join(' ', arguments)} failed (exit code {process.ExitCode}): {stderrTask.Result}");
        }

        return stdoutTask.Result;
    }

    /// <summary>
    /// Initializes the repository and creates a first commit containing the given files.
    /// Returns the commit SHA so tests can use it as a diff base.
    /// </summary>
    public async Task<string> InitAsync(params (string RelativePath, string Content)[] files)
    {
        await RunAsync("init", "-q");
        await RunAsync("config", "user.email", "cocodif-tests@example.com");
        await RunAsync("config", "user.name", "Cocodif Tests");
        await RunAsync("config", "commit.gpgsign", "false");

        foreach (var (relativePath, content) in files)
        {
            var fullPath = System.IO.Path.Combine(Path, relativePath);
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath)!);
            await File.WriteAllTextAsync(fullPath, content);
        }

        await RunAsync("add", ".");
        await RunAsync("commit", "-q", "-m", "initial");
        return (await RunAsync("rev-parse", "HEAD")).Trim();
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, true);
        }
        catch (IOException)
        {
            // Best-effort cleanup; temp directories are safe to leave behind.
        }
        catch (UnauthorizedAccessException)
        {
            // Same as above.
        }
    }
}
