using System.Runtime.Versioning;
using System.Security.Cryptography;
using Microsoft.Extensions.Hosting;

namespace DentalLocal.Infrastructure.Security;

[SupportedOSPlatform("windows")]
public sealed class MachineSecretProvider(IHostEnvironment env) : IMachineSecretProvider
{
    private static readonly object Lock = new();

    public byte[] GetOrCreateAutoBackupSecret() => GetOrCreateSecret("backup.secret");

    public byte[] GetOrCreateAuthTokenSecret() => GetOrCreateSecret("auth-token.secret");

    public void ImportAuthTokenSecretIfMissing(byte[] secret)
    {
        var secretPath = GetSecretPath("auth-token.secret");

        lock (Lock)
        {
            if (File.Exists(secretPath))
                return;

            WriteProtected(secretPath, secret);
        }
    }

    private byte[] GetOrCreateSecret(string fileName)
    {
        var secretPath = GetSecretPath(fileName);

        lock (Lock)
        {
            if (File.Exists(secretPath))
            {
                var protectedBytes = File.ReadAllBytes(secretPath);
                return ProtectedData.Unprotect(protectedBytes, optionalEntropy: null, DataProtectionScope.LocalMachine);
            }

            var secret = RandomNumberGenerator.GetBytes(32);
            WriteProtected(secretPath, secret);

            return secret;
        }
    }

    private static void WriteProtected(string secretPath, byte[] secret)
    {
        var protectedBytes = ProtectedData.Protect(secret, optionalEntropy: null, DataProtectionScope.LocalMachine);

        Directory.CreateDirectory(Path.GetDirectoryName(secretPath)!);
        File.WriteAllBytes(secretPath, protectedBytes);
    }

    private string GetSecretPath(string fileName)
    {
        var root = FindProjectRootDir(env.ContentRootPath);
        return Path.Combine(root, "Data", "Secrets", fileName);
    }

    private static string FindProjectRootDir(string start)
    {
        var dir = start;
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir, "DentalLocal.slnx")) || Directory.Exists(Path.Combine(dir, "src")))
                return dir;
            dir = Path.GetDirectoryName(dir);
        }
        return start;
    }
}
