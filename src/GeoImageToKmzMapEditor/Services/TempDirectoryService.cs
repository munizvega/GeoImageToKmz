using System.Diagnostics;
using System.Text.Json;
using Microsoft.VisualBasic.FileIO;

namespace GeoImageToKmzMapEditor.Services;

public sealed class TempDirectoryService : ITempDirectoryService
{
    private const string _configFileName = "appsettings.editor.json";
    private string _customTempDirectory = string.Empty;

    public string CustomTempDirectory
    {
        get => _customTempDirectory;
        set => SetCustomTempDirectory(value);
    }

    public string EffectiveTempDirectory
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(_customTempDirectory) && Directory.Exists(_customTempDirectory))
            {
                return _customTempDirectory;
            }

            return Path.Combine(Path.GetTempPath(), "GeoImageToKmzMapEditor");
        }
    }

    public bool IsCustomDirectoryConfigured =>
        !string.IsNullOrWhiteSpace(_customTempDirectory);

    public TempDirectoryService()
    {
        LoadConfig();
        EnsureEffectiveDirectoryCreated();
    }

    public void SetCustomTempDirectory(string? path)
    {
        string trimmed = path?.Trim() ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(trimmed))
        {
            if (!Directory.Exists(trimmed))
            {
                Directory.CreateDirectory(trimmed);
            }
            _customTempDirectory = Path.GetFullPath(trimmed);
        }
        else
        {
            _customTempDirectory = string.Empty;
        }

        SaveConfig();
        EnsureEffectiveDirectoryCreated();
    }

    public void ResetToDefault()
    {
        _customTempDirectory = string.Empty;
        SaveConfig();
        EnsureEffectiveDirectoryCreated();
    }

    public long GetTempDirectorySize()
    {
        string dir = EffectiveTempDirectory;
        if (!Directory.Exists(dir))
        {
            return 0;
        }

        try
        {
            return GetDirectorySize(new DirectoryInfo(dir));
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    public (int deletedFiles, int deletedDirs, long freedBytes) ClearTempDirectory()
    {
        string dir = EffectiveTempDirectory;
        if (!OperatingSystem.IsLinux() && !OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("Moving temporary files to the trash is supported only on Linux and Windows.");
        }

        if (!Directory.Exists(dir))
        {
            return (0, 0, 0);
        }

        int deletedFiles = 0;
        int deletedDirs = 0;
        long freedBytes = 0;

        DirectoryInfo di = new(dir);

        foreach (FileSystemInfo entry in di.EnumerateFileSystemInfos())
        {
            FileAttributes attributes = entry.Attributes;
            bool isDirectory = (attributes & FileAttributes.Directory) != 0;
            bool isLink = (attributes & FileAttributes.ReparsePoint) != 0;
            long size = isLink ? 0 : isDirectory ? GetDirectorySize((DirectoryInfo)entry) : ((FileInfo)entry).Length;

            if (OperatingSystem.IsLinux())
            {
                ProcessStartInfo startInfo = new("gio")
                {
                    UseShellExecute = false,
                    RedirectStandardError = true
                };
                startInfo.ArgumentList.Add("trash");
                startInfo.ArgumentList.Add("--");
                startInfo.ArgumentList.Add(entry.FullName);
                using Process process = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start gio trash.");
                string error = process.StandardError.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    throw new IOException($"Could not move '{entry.FullName}' to the trash: {error.Trim()}");
                }
            }
            else if (isDirectory)
            {
                FileSystem.DeleteDirectory(entry.FullName, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
            }
            else
            {
                FileSystem.DeleteFile(entry.FullName, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
            }

            if (isDirectory)
            {
                deletedDirs++;
            }
            else
            {
                deletedFiles++;
            }
            freedBytes += size;
        }

        return (deletedFiles, deletedDirs, freedBytes);
    }

    private static long GetDirectorySize(DirectoryInfo dirInfo)
    {
        long size = 0;
        EnumerationOptions options = new()
        {
            RecurseSubdirectories = true,
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = false
        };
        foreach (FileInfo fi in dirInfo.EnumerateFiles("*", options))
        {
            size += fi.Length;
        }
        return size;
    }

    private void EnsureEffectiveDirectoryCreated()
    {
        try
        {
            string dir = EffectiveTempDirectory;
            if (!Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }
        }
        catch
        {
            // Ignore
        }
    }

    private void LoadConfig()
    {
        try
        {
            string configPath = GetConfigFilePath();
            if (File.Exists(configPath))
            {
                string json = File.ReadAllText(configPath);
                using JsonDocument doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("CustomTempDirectory", out JsonElement elem))
                {
                    string? val = elem.GetString();
                    if (!string.IsNullOrWhiteSpace(val) && Directory.Exists(val))
                    {
                        _customTempDirectory = Path.GetFullPath(val);
                    }
                }
            }
        }
        catch
        {
            // Ignore configuration loading errors
        }
    }

    private void SaveConfig()
    {
        try
        {
            string configPath = GetConfigFilePath();
            string? dir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var configObj = new
            {
                CustomTempDirectory = _customTempDirectory
            };

            string json = JsonSerializer.Serialize(configObj, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
        }
        catch
        {
            // Ignore configuration saving errors
        }
    }

    private static string GetConfigFilePath()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "GeoImageToKmzMapEditor", _configFileName);
    }
}
