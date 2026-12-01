namespace DentalLocal.Infrastructure.Services;

internal static class BackupPathPolicy
{
    public static string Resolve(string rootDirectory, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
            throw new ArgumentException("Укажите относительный путь к резервной копии.", nameof(relativePath));

        var backupRoot = Path.GetFullPath(Path.Combine(rootDirectory, "Backups"));
        var fullPath = Path.GetFullPath(Path.Combine(rootDirectory, relativePath));
        var relativeToBackups = Path.GetRelativePath(backupRoot, fullPath);

        if (relativeToBackups == "."
            || relativeToBackups == ".."
            || relativeToBackups.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || Path.IsPathRooted(relativeToBackups)
            || !string.Equals(Path.GetExtension(fullPath), ".backup", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Путь резервной копии должен находиться внутри каталога Backups.", nameof(relativePath));
        }

        return fullPath;
    }
}
