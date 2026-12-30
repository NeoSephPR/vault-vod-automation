using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace VaultVod.Core;

public sealed record ProcessResult(int ExitCode, string Output, string Error);

public interface IProcessRunner
{
    /// <param name="capture">
    /// True returns the output. False lets the process write to this console, which keeps its live progress visible.
    /// </param>
    Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> arguments, bool capture, CancellationToken cancellationToken);
}

public sealed class ProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(string fileName, IEnumerable<string> arguments, bool capture, CancellationToken cancellationToken)
    {
        // ArgumentList escapes each value, so nothing in a title or path can turn into another argument.
        var startInfo = new ProcessStartInfo(fileName, arguments)
        {
            UseShellExecute = false,
            RedirectStandardOutput = capture,
            RedirectStandardError = capture,
        };
        if (capture)
        {
            startInfo.StandardOutputEncoding = Encoding.UTF8;
            startInfo.StandardErrorEncoding = Encoding.UTF8;
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            throw new VodException($"Could not start '{fileName}': {e.Message}. Check that it is installed, and set its full path in appsettings.json.", e);
        }

        try
        {
            // Both streams are read at once. Reading them in turn can deadlock when a pipe fills up.
            var output = capture ? process.StandardOutput.ReadToEndAsync(cancellationToken) : Task.FromResult("");
            var error = capture ? process.StandardError.ReadToEndAsync(cancellationToken) : Task.FromResult("");
            await Task.WhenAll(output, error, process.WaitForExitAsync(cancellationToken));

            // Ctrl+C reaches the process too, and it can exit before this one reacts.
            cancellationToken.ThrowIfCancellationRequested();
            return new ProcessResult(process.ExitCode, await output, await error);
        }
        catch (OperationCanceledException)
        {
            // The tree includes the FFmpeg process that TwitchDownloaderCLI starts.
            // Kill does nothing when the process has already exited.
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
    }
}
