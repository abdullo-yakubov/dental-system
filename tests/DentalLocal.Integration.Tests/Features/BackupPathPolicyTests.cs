using DentalLocal.Infrastructure.Services;

namespace DentalLocal.Integration.Tests.Features;

public class BackupPathPolicyTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "dentallocal-backup-path-tests");

    [Fact]
    public void Resolve_ListEntryPath_PointsToStoredBackup()
    {
        var result = BackupPathPolicy.Resolve(Root, Path.Combine("Backups", "manual", "backup_20261201.backup"));

        Assert.Equal(Path.GetFullPath(Path.Combine(Root, "Backups", "manual", "backup_20261201.backup")), result);
    }

    [Theory]
    [InlineData("../outside.backup")]
    [InlineData("Backups/../outside.backup")]
    [InlineData("Backups/manual/other.txt")]
    [InlineData("backup_20261201.backup")]
    public void Resolve_PathOutsideBackupRoot_IsRejected(string path)
    {
        Assert.Throws<ArgumentException>(() => BackupPathPolicy.Resolve(Root, path));
    }

    [Fact]
    public void Resolve_AbsolutePath_IsRejected()
    {
        var absolutePath = Path.Combine(Root, "Backups", "manual", "backup_20261201.backup");

        Assert.Throws<ArgumentException>(() => BackupPathPolicy.Resolve(Root, absolutePath));
    }
}
