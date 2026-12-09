using Serilog;
using System.Diagnostics;

namespace Blep.Core;

public class VersionCheckManager
{
    private readonly ILogger _logger = Log.ForContext<VersionCheckManager>();
    public string CurrentVersion { get; private set; } = "Unknown";
    public Task<string>? _currentTask;
    public bool IsChekInProgress => _currentTask is { IsCompleted: false };


    public void CheckCurrent(string path)
    {
        if (IsChekInProgress)
            return;
        CurrentVersion = "In progress...";
        _currentTask = GetCurrentGameVersionAsync(path);        
    }

    public void Update()
    {
        if (_currentTask is not { IsCompleted: true } completedTask)
        {
            return;
        }
        if (completedTask is { IsFaulted: true })
        {
            _logger.Error(completedTask.Exception.Message, "Error during version check:");
            _currentTask = null;
            CurrentVersion = "Error during version check";
            return;
        }
            
        _currentTask = null;
        CurrentVersion = completedTask.GetAwaiter().GetResult();
    }

    private static async Task<string> GetCurrentGameVersionAsync(string path)
    {
        if(string.IsNullOrEmpty(path))
            throw new ArgumentNullException("Path to game is empty", nameof(path));

        path = Path.GetFullPath(path);

        if (!Directory.Exists(path)) 
            throw new DirectoryNotFoundException($"Directory not found: {path}");

        string executablePath = Path.Combine(path, "Vintagestory.exe");

        if (!File.Exists(executablePath))
            throw new FileNotFoundException("Vintagestory.exe not found", executablePath);

        var startInfo = new ProcessStartInfo 
        {
            FileName = executablePath,
            WorkingDirectory = path,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
            Arguments = "-v"
        };

        using var process = new Process { StartInfo = startInfo };

        if (!process.Start())
            throw new Exception("Failed to start Vintagestory.exe");

        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();

        await process.WaitForExitAsync();

        string output = (await outputTask).Trim();
        string error = (await errorTask).Trim();

        if (process.ExitCode != 0)
            throw new Exception($"Vintagestroy.exe exited with code {process.ExitCode}. {error}");

        if (string.IsNullOrWhiteSpace(output))
            throw new Exception($"Vintagestroy.exe returned empty version. Error: {error}");

        return output;
    }
}
