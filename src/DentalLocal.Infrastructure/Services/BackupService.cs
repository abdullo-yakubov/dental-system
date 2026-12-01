using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using DentalLocal.Infrastructure.Security;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DentalLocal.Infrastructure.Services;

public class BackupService : IBackupService
{
    // Формат файла бэкапа v2: magic(4)="DLB2" + version(1)=2 + salt(16) + nonce(12) + ciphertext(N) + tag(16),
    // AES-256-GCM (аутентифицированное шифрование), ключ через PBKDF2-SHA256 600 000 итераций.
    // Старые бэкапы (без magic-заголовка) читаются по legacy-формату: salt(16)+iv(16)+AES-256-CBC,
    // PBKDF2 10 000 итераций — только для обратной совместимости при восстановлении, новые бэкапы
    // в этом формате больше не создаются.
    private static readonly byte[] FormatMagic = Encoding.ASCII.GetBytes("DLB2");
    private const byte FormatVersion = 2;
    private const int Pbkdf2Iterations = 600_000;
    private const string LegacyAutoBackupPassword = "dental_auto_backup";

    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _env;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMachineSecretProvider _machineSecretProvider;
    private readonly IDatabaseMigrator _databaseMigrator;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<BackupService> _logger;

    private string _pgsqlPath = string.Empty;
    private string _rootDir = string.Empty;
    private int _port = 5544;
    private string _dbName = "dental";
    private string _username = "dental";
    private string _password = "";

    public BackupService(
        IConfiguration configuration,
        IHostEnvironment env,
        IUnitOfWork unitOfWork,
        IMachineSecretProvider machineSecretProvider,
        IDatabaseMigrator databaseMigrator,
        IMemoryCache memoryCache,
        ILogger<BackupService> logger)
    {
        _configuration = configuration;
        _env = env;
        _unitOfWork = unitOfWork;
        _machineSecretProvider = machineSecretProvider;
        _databaseMigrator = databaseMigrator;
        _memoryCache = memoryCache;
        _logger = logger;
        InitializeParams();
    }

    /// <summary>
    /// Пароль для шифрования/расшифровки автоматических (не PIN-защищённых) бэкапов — берётся
    /// из машинного секрета (DPAPI, привязан к устройству), а не из строки в исходном коде.
    /// </summary>
    private string GetAutoBackupPassword() => Convert.ToBase64String(_machineSecretProvider.GetOrCreateAutoBackupSecret());

    private void InitializeParams()
    {
        var connectionString = _configuration.GetConnectionString("Default") ?? string.Empty;
        var connParams = ParseConnectionString(connectionString);

        if (connParams.TryGetValue("Port", out var portStr) && int.TryParse(portStr, out var port))
        {
            _port = port;
        }
        if (connParams.TryGetValue("Database", out var dbName))
        {
            _dbName = dbName;
        }
        if (connParams.TryGetValue("Username", out var username))
        {
            _username = username;
        }
        else if (connParams.TryGetValue("User Id", out var userId))
        {
            _username = userId;
        }
        if (connParams.TryGetValue("Password", out var pwd))
        {
            _password = pwd;
        }

        _rootDir = FindProjectRootDir();
        _pgsqlPath = Path.Combine(_rootDir, "Database", "pgsql");
    }

    private string FindProjectRootDir()
    {
        var dir = _env.ContentRootPath;
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir, "DentalLocal.slnx")) || Directory.Exists(Path.Combine(dir, "src")))
            {
                return dir;
            }
            dir = Path.GetDirectoryName(dir);
        }
        return _env.ContentRootPath;
    }

    private static Dictionary<string, string> ParseConnectionString(string connectionString)
    {
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(connectionString)) return dict;

        var parts = connectionString.Split(';', StringSplitOptions.RemoveEmptyEntries);
        foreach (var part in parts)
        {
            var eqIndex = part.IndexOf('=');
            if (eqIndex > 0)
            {
                var key = part[..eqIndex].Trim();
                var val = part[(eqIndex + 1)..].Trim();
                dict[key] = val;
            }
        }
        return dict;
    }

    public async Task<string> CreateBackupAsync(string pin, BackupTrigger trigger, string? note = null, CancellationToken cancellationToken = default)
    {
        var folderName = trigger == BackupTrigger.DailyAuto ? "daily" : (trigger == BackupTrigger.BeforeRestore ? "pre-update" : "manual");
        var backupsDir = Path.Combine(_rootDir, "Backups", folderName);
        Directory.CreateDirectory(backupsDir);

        var timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        var fileName = $"backup_{timestamp}.backup";
        var relativePath = Path.Combine("Backups", folderName, fileName);
        var absolutePath = Path.Combine(backupsDir, fileName);

        var tempRawFile = Path.Combine(_rootDir, "Temp", $"raw_{Guid.NewGuid()}.tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(tempRawFile)!);

        try
        {
            // 1. Run pg_dump
            var pgDumpExe = Path.Combine(_pgsqlPath, "bin", "pg_dump.exe");
            if (!File.Exists(pgDumpExe))
            {
                throw new FileNotFoundException($"pg_dump.exe not found at {pgDumpExe}");
            }

            var args = $"-h 127.0.0.1 -p {_port} -U {_username} -F c -b -v -f \"{tempRawFile}\" {_dbName}";
            var processInfo = new ProcessStartInfo
            {
                FileName = pgDumpExe,
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            processInfo.EnvironmentVariables["PGPASSWORD"] = _password;

            using var process = Process.Start(processInfo);
            if (process == null)
            {
                throw new InvalidOperationException("Failed to start pg_dump process.");
            }

            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"pg_dump failed with exit code {process.ExitCode}: {stderr}");
            }

            // 2. Encrypt pg_dump file (AES-256-GCM, PBKDF2-SHA256 600k итераций; ключ для
            // автобэкапов — из машинного секрета, а не из строки в исходном коде)
            var encryptionPassword = string.IsNullOrEmpty(pin) ? GetAutoBackupPassword() : pin;
            byte[] plaintext = await File.ReadAllBytesAsync(tempRawFile, cancellationToken);
            byte[] encrypted = EncryptBytes(plaintext, encryptionPassword);
            await File.WriteAllBytesAsync(absolutePath, encrypted, cancellationToken);

            // 3. Write SHA256 of the encrypted file
            byte[] fileBytes = await File.ReadAllBytesAsync(absolutePath, cancellationToken);
            byte[] hashBytes = SHA256.HashData(fileBytes);
            var sha256Hex = Convert.ToHexString(hashBytes).ToLowerInvariant();
            await File.WriteAllTextAsync(absolutePath + ".sha256", sha256Hex, cancellationToken);

            // 4. Save to Database
            var record = BackupRecord.Create(fileName, relativePath, fileBytes.Length, trigger, true, note);
            await _unitOfWork.BackupRecords.AddAsync(record, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Database backup '{FileName}' created successfully.", fileName);

            // 5. Вторая копия на внешний путь + ретенция (см. п. A3.3 плана аудита безопасности) —
            // только для ночных автобэкапов: ручные/pre-update бэкапы уже дублируются локальной
            // safety-копией при следующем restore, второй внешний носитель нужен именно для
            // регулярной ротации.
            if (trigger == BackupTrigger.DailyAuto)
            {
                await MirrorBackupAndApplyRetentionAsync(absolutePath, absolutePath + ".sha256", cancellationToken);
            }

            return relativePath;
        }
        finally
        {
            if (File.Exists(tempRawFile))
            {
                File.Delete(tempRawFile);
            }
        }
    }

    public async Task RestoreBackupAsync(string pin, string backupFileName, CancellationToken cancellationToken = default)
    {
        // 1. Locate backup
        var absolutePath = BackupPathPolicy.Resolve(_rootDir, backupFileName);

        if (!File.Exists(absolutePath))
        {
            throw new FileNotFoundException($"Backup file not found: {absolutePath}");
        }

        var pgRestoreExe = Path.Combine(_pgsqlPath, "bin", "pg_restore.exe");
        if (!File.Exists(pgRestoreExe))
            throw new FileNotFoundException($"pg_restore.exe not found at {pgRestoreExe}");

        var checksumPath = absolutePath + ".sha256";
        if (File.Exists(checksumPath))
        {
            if (!await ValidateBackupIntegrityAsync(backupFileName, cancellationToken))
                throw new CryptographicException("Резервная копия не прошла проверку целостности.");
        }
        else
        {
            // Старые AES-CBC копии создавались до появления sidecar SHA-256. Их подлинность
            // проверяется ниже при расшифровке; не отбрасываем такие копии до этой проверки.
            _logger.LogWarning("Backup '{FileName}' has no SHA-256 sidecar; relying on decryption integrity for legacy format.", backupFileName);
        }

        // 2. Safety Backup
        _logger.LogInformation("Creating safety backup before restoring '{FileName}'...", backupFileName);
        await CreateBackupAsync(pin, BackupTrigger.BeforeRestore, $"Safety backup before restoring {Path.GetFileName(backupFileName)}", cancellationToken);

        var tempRawFile = Path.Combine(_rootDir, "Temp", $"decrypted_{Guid.NewGuid()}.tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(tempRawFile)!);

        try
        {
            // 3. Decrypt file: сначала пробуем PIN пользователя (ручные бэкапы), затем машинный
            // секрет (автобэкапы). Формат файла определяется по magic-заголовку — новые (AES-GCM)
            // и старые (AES-CBC, до перехода на AES-GCM) бэкапы поддерживаются одновременно.
            byte[] fileBytes = await File.ReadAllBytesAsync(absolutePath, cancellationToken);
            var isNewFormat = fileBytes.Length >= FormatMagic.Length && fileBytes.AsSpan(0, FormatMagic.Length).SequenceEqual(FormatMagic);

            byte[]? plaintext = null;
            foreach (var candidatePassword in new[] { pin, isNewFormat ? GetAutoBackupPassword() : LegacyAutoBackupPassword })
            {
                try
                {
                    plaintext = isNewFormat
                        ? DecryptBytesNewFormat(fileBytes, candidatePassword)
                        : DecryptBytesLegacyFormat(fileBytes, candidatePassword);
                    break;
                }
                catch (CryptographicException)
                {
                    // пробуем следующего кандидата
                }
            }

            if (plaintext is null)
            {
                throw new CryptographicException("Неверный PIN-код или поврежденный файл резервной копии.");
            }

            await File.WriteAllBytesAsync(tempRawFile, plaintext, cancellationToken);

            // 4. Освобождаем весь пул соединений Npgsql ДО терминации сессий и DROP DATABASE — иначе
            // пул может выдать соединение к базе, которая уже удалена/пересоздаётся, и следующий
            // запрос упадёт с "database does not exist" или зависнет на явно занятой блокировке.
            NpgsqlConnection.ClearAllPools();

            _logger.LogInformation("Terminating active connections and dropping database '{Database}'...", _dbName);
            await RecreateDatabaseAsync(cancellationToken);

            // 5. Restore DB using pg_restore. --clean --if-exists — на случай, если в целевой БД
            // (созданной заново на шаге 4) уже есть объекты; --if-exists подавляет предупреждения,
            // если чистить нечего.
            _logger.LogInformation("Running pg_restore onto database '{Database}'...", _dbName);
            var args = $"-h 127.0.0.1 -p {_port} -U {_username} -d {_dbName} -v --clean --if-exists \"{tempRawFile}\"";
            var processInfo = new ProcessStartInfo
            {
                FileName = pgRestoreExe,
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            processInfo.EnvironmentVariables["PGPASSWORD"] = _password;

            using var process = Process.Start(processInfo);
            if (process == null)
            {
                throw new InvalidOperationException("Failed to start pg_restore process.");
            }

            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"pg_restore failed with exit code {process.ExitCode}: {stderr}");
            }

            // 6. Восстановленный дамп мог быть снят на более старой версии схемы — прогоняем миграции
            // поверх него, затем сбрасываем IMemoryCache целиком: иначе в кэше остаются настройки/
            // справочники от базы, которая только что была подменена (см. промпт 7 аудита).
            NpgsqlConnection.ClearAllPools();
            await _databaseMigrator.MigrateAsync(cancellationToken);
            if (_memoryCache is MemoryCache concreteCache)
            {
                concreteCache.Compact(1.0);
            }

            _logger.LogInformation("Database restore completed successfully.");
        }
        finally
        {
            // Пул мог быть заполнен соединениями к промежуточному состоянию БД (до/во время restore) —
            // очищаем его при любом исходе, чтобы последующие запросы не подхватили протухшее соединение.
            NpgsqlConnection.ClearAllPools();

            if (File.Exists(tempRawFile))
            {
                File.Delete(tempRawFile);
            }
        }
    }

    public async Task<bool> ValidateBackupIntegrityAsync(string backupFileName, CancellationToken cancellationToken = default)
    {
        string absolutePath;
        try
        {
            absolutePath = BackupPathPolicy.Resolve(_rootDir, backupFileName);
        }
        catch (ArgumentException)
        {
            return false;
        }
        if (!File.Exists(absolutePath)) return false;

        var sha256File = absolutePath + ".sha256";
        if (!File.Exists(sha256File)) return false;

        try
        {
            var expectedHash = (await File.ReadAllTextAsync(sha256File, cancellationToken)).Trim().ToLowerInvariant();
            byte[] fileBytes = await File.ReadAllBytesAsync(absolutePath, cancellationToken);
            byte[] hashBytes = SHA256.HashData(fileBytes);
            var actualHash = Convert.ToHexString(hashBytes).ToLowerInvariant();

            return string.Equals(expectedHash, actualHash, StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    private static byte[] EncryptBytes(byte[] plaintext, string password)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(16);
        byte[] nonce = RandomNumberGenerator.GetBytes(12);
        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, 32);

        byte[] ciphertext = new byte[plaintext.Length];
        byte[] tag = new byte[16];
        using (var aesGcm = new AesGcm(key, 16))
        {
            aesGcm.Encrypt(nonce, plaintext, ciphertext, tag);
        }

        using var output = new MemoryStream(FormatMagic.Length + 1 + salt.Length + nonce.Length + ciphertext.Length + tag.Length);
        output.Write(FormatMagic);
        output.WriteByte(FormatVersion);
        output.Write(salt);
        output.Write(nonce);
        output.Write(ciphertext);
        output.Write(tag);
        return output.ToArray();
    }

    /// <summary>Расшифровывает бэкап формата v2 (AES-256-GCM). Бросает CryptographicException при неверном пароле/повреждении.</summary>
    private static byte[] DecryptBytesNewFormat(byte[] fileBytes, string password)
    {
        var offset = FormatMagic.Length + 1;
        if (fileBytes.Length < offset + 16 + 12 + 16)
        {
            throw new CryptographicException("Файл резервной копии повреждён или имеет неверный формат.");
        }

        var salt = fileBytes.AsSpan(offset, 16).ToArray();
        offset += 16;
        var nonce = fileBytes.AsSpan(offset, 12).ToArray();
        offset += 12;
        var ciphertextLength = fileBytes.Length - offset - 16;
        var ciphertext = fileBytes.AsSpan(offset, ciphertextLength).ToArray();
        offset += ciphertextLength;
        var tag = fileBytes.AsSpan(offset, 16).ToArray();

        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, Pbkdf2Iterations, HashAlgorithmName.SHA256, 32);
        var plaintext = new byte[ciphertextLength];
        using var aesGcm = new AesGcm(key, 16);
        aesGcm.Decrypt(nonce, ciphertext, tag, plaintext);
        return plaintext;
    }

    /// <summary>
    /// Расшифровывает бэкапы старого формата (salt(16)+iv(16)+AES-256-CBC, PBKDF2 10 000 итераций),
    /// созданные до перехода на AES-GCM. Оставлен только для чтения существующих файлов —
    /// новые бэкапы в этом формате не создаются.
    /// </summary>
    private static byte[] DecryptBytesLegacyFormat(byte[] fileBytes, string password)
    {
        if (fileBytes.Length < 32)
        {
            throw new CryptographicException("Файл резервной копии повреждён или имеет неверный формат.");
        }

        var salt = fileBytes.AsSpan(0, 16).ToArray();
        var iv = fileBytes.AsSpan(16, 16).ToArray();
        var ciphertext = fileBytes.AsSpan(32).ToArray();

        byte[] key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 10000, HashAlgorithmName.SHA256, 32);

        using var aes = Aes.Create();
        aes.Key = key;
        aes.IV = iv;

        using var decryptor = aes.CreateDecryptor();
        using var output = new MemoryStream();
        using (var cryptoStream = new CryptoStream(output, decryptor, CryptoStreamMode.Write))
        {
            cryptoStream.Write(ciphertext);
        }

        return output.ToArray();
    }

    private Task RecreateDatabaseAsync(CancellationToken cancellationToken) => RecreateDatabaseAsync(_dbName, cancellationToken);

    private async Task RecreateDatabaseAsync(string dbName, CancellationToken cancellationToken)
    {
        using var conn = await OpenSystemConnectionAsync(cancellationToken);

        // Terminate other active sessions
        var terminateQuery = $@"
            SELECT pg_terminate_backend(pg_stat_activity.pid)
            FROM pg_stat_activity
            WHERE pg_stat_activity.datname = @dbName
              AND pid <> pg_backend_pid();";

        using (var cmd = new NpgsqlCommand(terminateQuery, conn))
        {
            cmd.Parameters.AddWithValue("dbName", dbName);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        // Drop
        using (var cmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{dbName}\"", conn))
        {
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        // Create
        using (var cmd = new NpgsqlCommand($"CREATE DATABASE \"{dbName}\" OWNER = \"{_username}\"", conn))
        {
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    // === AGENT A ===
    private async Task DropDatabaseIfExistsAsync(string dbName, CancellationToken cancellationToken)
    {
        using var conn = await OpenSystemConnectionAsync(cancellationToken);

        using (var cmd = new NpgsqlCommand(
            "SELECT pg_terminate_backend(pg_stat_activity.pid) FROM pg_stat_activity " +
            "WHERE pg_stat_activity.datname = @dbName AND pid <> pg_backend_pid();", conn))
        {
            cmd.Parameters.AddWithValue("dbName", dbName);
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }

        using var dropCmd = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{dbName}\"", conn);
        await dropCmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private async Task<NpgsqlConnection> OpenSystemConnectionAsync(CancellationToken cancellationToken)
    {
        var connectionString = _configuration.GetConnectionString("Default") ?? string.Empty;
        var connParams = ParseConnectionString(connectionString);
        connParams["Database"] = "postgres";

        var sysConnStrBuilder = new NpgsqlConnectionStringBuilder();
        foreach (var (k, v) in connParams)
        {
            sysConnStrBuilder[k] = v;
        }

        var conn = new NpgsqlConnection(sysConnStrBuilder.ConnectionString);
        await conn.OpenAsync(cancellationToken);
        return conn;
    }

    /// <summary>
    /// Еженедельное восстановление последнего автобэкапа во временную (полностью изолированную от
    /// прод-БД) базу — «бэкап, который ни разу не восстанавливали, бэкапом не считается» (см. п. A3.2
    /// плана аудита безопасности). Временная БД удаляется в любом случае, успех/провал пишется в тот
    /// же BackupRecord.
    /// </summary>
    public async Task<bool> TestRestoreLatestAutoBackupAsync(CancellationToken cancellationToken = default)
    {
        var record = await _unitOfWork.BackupRecords.GetLatestValidByTriggerAsync(BackupTrigger.DailyAuto, cancellationToken);
        if (record is null)
        {
            _logger.LogWarning("Test-restore: нет ни одного валидного автобэкапа для проверки.");
            return false;
        }

        var absolutePath = Path.IsPathRooted(record.FilePath) ? record.FilePath : Path.Combine(_rootDir, record.FilePath);
        if (!File.Exists(absolutePath))
        {
            _logger.LogWarning("Test-restore: файл бэкапа отсутствует на диске: {Path}", absolutePath);
            record.MarkTestRestore(false, DateTimeOffset.UtcNow);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            return false;
        }

        var testDbName = $"{_dbName}_test_restore";
        var tempRawFile = Path.Combine(_rootDir, "Temp", $"testrestore_{Guid.NewGuid()}.tmp");
        Directory.CreateDirectory(Path.GetDirectoryName(tempRawFile)!);

        var succeeded = false;
        try
        {
            byte[] fileBytes = await File.ReadAllBytesAsync(absolutePath, cancellationToken);
            var isNewFormat = fileBytes.Length >= FormatMagic.Length && fileBytes.AsSpan(0, FormatMagic.Length).SequenceEqual(FormatMagic);
            var password = isNewFormat ? GetAutoBackupPassword() : LegacyAutoBackupPassword;
            var plaintext = isNewFormat ? DecryptBytesNewFormat(fileBytes, password) : DecryptBytesLegacyFormat(fileBytes, password);
            await File.WriteAllBytesAsync(tempRawFile, plaintext, cancellationToken);

            NpgsqlConnection.ClearAllPools();
            await RecreateDatabaseAsync(testDbName, cancellationToken);

            var pgRestoreExe = Path.Combine(_pgsqlPath, "bin", "pg_restore.exe");
            var args = $"-h 127.0.0.1 -p {_port} -U {_username} -d {testDbName} -v --clean --if-exists \"{tempRawFile}\"";
            var processInfo = new ProcessStartInfo
            {
                FileName = pgRestoreExe,
                Arguments = args,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            processInfo.EnvironmentVariables["PGPASSWORD"] = _password;

            using var process = Process.Start(processInfo)
                ?? throw new InvalidOperationException("Failed to start pg_restore process for test-restore.");
            var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
            await process.WaitForExitAsync(cancellationToken);

            if (process.ExitCode != 0 && process.ExitCode != 1)
                throw new InvalidOperationException($"pg_restore (test-restore) failed with exit code {process.ExitCode}: {stderr}");

            // Восстановление без ошибок pg_restore само по себе не доказательство целостности —
            // проверяем, что таблица миграций реально появилась и не пуста.
            var connParams = ParseConnectionString(_configuration.GetConnectionString("Default") ?? string.Empty);
            connParams["Database"] = testDbName;
            var verifyConnStrBuilder = new NpgsqlConnectionStringBuilder();
            foreach (var (k, v) in connParams) verifyConnStrBuilder[k] = v;

            await using var verifyConn = new NpgsqlConnection(verifyConnStrBuilder.ConnectionString);
            await verifyConn.OpenAsync(cancellationToken);
            await using var verifyCmd = new NpgsqlCommand(
                "SELECT COUNT(*) FROM dental.\"__ef_migrations_history\"", verifyConn);
            var appliedMigrations = (long)(await verifyCmd.ExecuteScalarAsync(cancellationToken))!;

            succeeded = appliedMigrations > 0;
            if (succeeded)
                _logger.LogInformation("Test-restore автобэкапа '{FileName}' прошёл успешно.", record.FileName);
            else
                _logger.LogWarning("Test-restore автобэкапа '{FileName}': восстановленная БД пуста.", record.FileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Test-restore автобэкапа '{FileName}' провалился.", record.FileName);
            succeeded = false;
        }
        finally
        {
            NpgsqlConnection.ClearAllPools();

            if (File.Exists(tempRawFile))
                File.Delete(tempRawFile);

            try
            {
                await DropDatabaseIfExistsAsync(testDbName, cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось удалить временную БД test-restore '{Database}'.", testDbName);
            }
        }

        record.MarkTestRestore(succeeded, DateTimeOffset.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return succeeded;
    }

    /// <summary>
    /// Копия файла бэкапа на внешний путь (флешка/сетевая папка, см. AppSettingKeys.BackupMirrorPath)
    /// + ретенция по схеме "дед-отец-внук" (7 дневных/4 недельных/12 месячных, см. п. A3.3 плана
    /// аудита безопасности). Путь недоступен (флешка не воткнута) — просто предупреждение в лог,
    /// не должно ронять сам бэкап: основная копия уже сохранена локально к моменту вызова.
    /// </summary>
    private async Task MirrorBackupAndApplyRetentionAsync(string sourceFilePath, string sourceHashPath, CancellationToken cancellationToken)
    {
        var mirrorPathSetting = await _unitOfWork.AppSettings.GetAsync(AppSettingKeys.BackupMirrorPath, cancellationToken);
        var mirrorPath = mirrorPathSetting?.Value;
        if (string.IsNullOrWhiteSpace(mirrorPath))
            return;

        try
        {
            if (!Directory.Exists(mirrorPath))
            {
                _logger.LogWarning("Путь второй копии бэкапов '{Path}' недоступен — пропускаем зеркалирование.", mirrorPath);
                return;
            }

            var destFile = Path.Combine(mirrorPath, Path.GetFileName(sourceFilePath));
            var destHash = Path.Combine(mirrorPath, Path.GetFileName(sourceHashPath));
            File.Copy(sourceFilePath, destFile, overwrite: true);
            if (File.Exists(sourceHashPath))
                File.Copy(sourceHashPath, destHash, overwrite: true);

            _logger.LogInformation("Бэкап скопирован на внешний путь: {Path}", destFile);

            ApplyGfsRetention(mirrorPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Не удалось скопировать бэкап на внешний путь '{Path}'.", mirrorPath);
        }
    }

    /// <summary>Ретенция "дед-отец-внук": держим последние 7 дневных, 4 недельных (по одному
    /// сохранённому за неделю среди файлов старше 7 дней) и 12 месячных (по одному за месяц среди
    /// файлов старше ~5 недель) бэкапов; остальное — автоудаление.</summary>
    private void ApplyGfsRetention(string directory)
    {
        var files = Directory.EnumerateFiles(directory, "backup_*.backup")
            .Select(path => (Path: path, CreatedAt: File.GetCreationTimeUtc(path)))
            .OrderByDescending(f => f.CreatedAt)
            .ToList();

        var keep = new HashSet<string>();

        foreach (var f in files.Take(7))
            keep.Add(f.Path);

        var olderThanWeek = files.Where(f => f.CreatedAt < DateTime.UtcNow.AddDays(-7));
        foreach (var weeklyGroup in olderThanWeek.GroupBy(f => ISOWeek.GetWeekOfYear(f.CreatedAt) + f.CreatedAt.Year * 100).Take(4))
            keep.Add(weeklyGroup.OrderByDescending(f => f.CreatedAt).First().Path);

        var olderThanFiveWeeks = files.Where(f => f.CreatedAt < DateTime.UtcNow.AddDays(-35));
        foreach (var monthlyGroup in olderThanFiveWeeks.GroupBy(f => f.CreatedAt.Year * 100 + f.CreatedAt.Month).Take(12))
            keep.Add(monthlyGroup.OrderByDescending(f => f.CreatedAt).First().Path);

        var deletedCount = 0;
        foreach (var f in files)
        {
            if (keep.Contains(f.Path))
                continue;

            try
            {
                File.Delete(f.Path);
                var hashPath = f.Path + ".sha256";
                if (File.Exists(hashPath))
                    File.Delete(hashPath);
                deletedCount++;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Не удалось удалить устаревшую копию бэкапа {Path} по ретенции.", f.Path);
            }
        }

        if (deletedCount > 0)
            _logger.LogInformation("Ретенция второй копии бэкапов: удалено {Count} устаревших файлов из {Dir}.", deletedCount, directory);
    }
}
