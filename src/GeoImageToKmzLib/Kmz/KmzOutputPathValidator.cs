namespace GeoImageToKmzLib.Kmz;

public static class KmzOutputPathValidator
{
    private static readonly StringComparer _pathComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    public static void ValidateDoesNotOverwriteInputs(IEnumerable<string> inputFilePaths, string outputFilePath)
    {
        ArgumentNullException.ThrowIfNull(inputFilePaths);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFilePath);

        string normalizedOutputPath = ResolvePath(outputFilePath);
        foreach (string inputFilePath in inputFilePaths.Where(path => !string.IsNullOrWhiteSpace(path)))
        {
            string normalizedInputPath = ResolvePath(inputFilePath);
            if (_pathComparer.Equals(normalizedInputPath, normalizedOutputPath))
            {
                throw new ArgumentException(
                    $"The output path cannot be the same as an input file: '{inputFilePath}'.",
                    nameof(outputFilePath));
            }
        }
    }

    private static string ResolvePath(string path)
    {
        string fullPath = Path.GetFullPath(path);
        string? root = Path.GetPathRoot(fullPath);
        if (string.IsNullOrEmpty(root))
        {
            return fullPath;
        }

        string resolvedPath = root;
        foreach (string segment in fullPath[root.Length..].Split(
                     [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                     StringSplitOptions.RemoveEmptyEntries))
        {
            string candidatePath = Path.Combine(resolvedPath, segment);
            if (!File.Exists(candidatePath) && !Directory.Exists(candidatePath))
            {
                resolvedPath = candidatePath;
                continue;
            }

            FileSystemInfo fileSystemInfo = Directory.Exists(candidatePath)
                ? new DirectoryInfo(candidatePath)
                : new FileInfo(candidatePath);
            FileSystemInfo? linkTarget = fileSystemInfo.ResolveLinkTarget(returnFinalTarget: true);
            resolvedPath = linkTarget?.FullName ?? candidatePath;
        }

        return Path.GetFullPath(resolvedPath);
    }
}