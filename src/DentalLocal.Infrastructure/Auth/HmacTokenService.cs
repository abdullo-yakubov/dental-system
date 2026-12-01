using System.Security.Cryptography;
using System.Text;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Common;
using DentalLocal.Domain.Repositories;
using DentalLocal.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;

namespace DentalLocal.Infrastructure.Auth;

/// <summary>
/// Локальный bearer-токен: "{expiryUnixSeconds}.{base64(HMAC-SHA256)}" на уровне рабочей станции
/// (общий PIN клиники, без идентичности), либо "{userIdN}.{role}.{expiryUnixSeconds}.{base64(...)}"
/// после выбора сотрудника (см. п. A2.3 плана аудита безопасности, [[0005-hmac-vs-jwt]]). Подписан
/// машинным секретом, сгенерированным при первом запуске и хранящимся зашифрованным через DPAPI
/// (см. п.17 ТЗ: срок 12 ч; см. п. A1.4 — секрет раньше лежал в app_settings). Если секрет ещё лежит
/// в БД (апгрейд с более старой версии) — переносится в DPAPI один раз и удаляется из app_settings.
/// Секрет кэшируется в процессе — сервис регистрируется как singleton, а зависимые от DbContext
/// репозитории резолвятся через <see cref="IServiceScopeFactory"/> только один раз при первом обращении.
/// </summary>
public sealed class HmacTokenService(IServiceScopeFactory scopeFactory) : ITokenService
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromHours(12);
    private static readonly TimeSpan FileLinkLifetime = TimeSpan.FromMinutes(5);

    private byte[]? _secret;
    private readonly SemaphoreSlim _secretLock = new(1, 1);

    public async Task<(string Token, DateTimeOffset ExpiresAt)> IssueAsync(CancellationToken cancellationToken = default)
    {
        var secret = await GetSecretAsync(cancellationToken);
        var expiresAt = DateTimeOffset.UtcNow.Add(TokenLifetime);
        var payload = expiresAt.ToUnixTimeSeconds().ToString();

        return (CreateToken(secret, payload), expiresAt);
    }

    public async Task<(string Token, DateTimeOffset ExpiresAt)> IssueForUserAsync(Guid userId, string role, CancellationToken cancellationToken = default)
    {
        var secret = await GetSecretAsync(cancellationToken);
        var expiresAt = DateTimeOffset.UtcNow.Add(TokenLifetime);
        var payload = $"{userId:N}.{role}.{expiresAt.ToUnixTimeSeconds()}";

        return (CreateToken(secret, payload), expiresAt);
    }

    public async Task<TokenPrincipal?> ValidateAndParseAsync(string token, CancellationToken cancellationToken = default)
    {
        var lastDot = token.LastIndexOf('.');
        if (lastDot <= 0)
            return null;

        var payload = token[..lastDot];

        byte[] providedSignature;
        try
        {
            providedSignature = Convert.FromBase64String(token[(lastDot + 1)..]);
        }
        catch (FormatException)
        {
            return null;
        }

        var secret = await GetSecretAsync(cancellationToken);
        var expectedSignature = ComputeSignature(secret, payload);
        if (!CryptographicOperations.FixedTimeEquals(providedSignature, expectedSignature))
            return null;

        var parts = payload.Split('.');
        long expiryUnixSeconds;
        Guid? userId = null;
        string? role = null;

        switch (parts.Length)
        {
            case 1:
                if (!long.TryParse(parts[0], out expiryUnixSeconds))
                    return null;
                break;
            case 3:
                if (!Guid.TryParseExact(parts[0], "N", out var parsedUserId))
                    return null;
                if (!long.TryParse(parts[2], out expiryUnixSeconds))
                    return null;
                userId = parsedUserId;
                role = parts[1];
                break;
            default:
                return null;
        }

        if (DateTimeOffset.FromUnixTimeSeconds(expiryUnixSeconds) < DateTimeOffset.UtcNow)
            return null;

        return new TokenPrincipal(userId, role);
    }

    private static string CreateToken(byte[] secret, string payload)
    {
        var signature = ComputeSignature(secret, payload);
        return $"{payload}.{Convert.ToBase64String(signature)}";
    }

    private static byte[] ComputeSignature(byte[] secret, string payload) =>
        HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes(payload));

    public async Task<(string Signature, DateTimeOffset ExpiresAt)> IssueFileLinkAsync(Guid fileId, CancellationToken cancellationToken = default)
    {
        var secret = await GetSecretAsync(cancellationToken);
        var expiresAt = DateTimeOffset.UtcNow.Add(FileLinkLifetime);
        var expiryUnixSeconds = expiresAt.ToUnixTimeSeconds();
        var signature = ComputeFileLinkSignature(secret, fileId, expiryUnixSeconds);

        return (Convert.ToBase64String(signature), expiresAt);
    }

    public async Task<bool> ValidateFileLinkAsync(Guid fileId, long expiryUnixSeconds, string signature, CancellationToken cancellationToken = default)
    {
        if (DateTimeOffset.FromUnixTimeSeconds(expiryUnixSeconds) < DateTimeOffset.UtcNow)
            return false;

        byte[] providedSignature;
        try
        {
            providedSignature = Convert.FromBase64String(signature);
        }
        catch (FormatException)
        {
            return false;
        }

        var secret = await GetSecretAsync(cancellationToken);
        var expectedSignature = ComputeFileLinkSignature(secret, fileId, expiryUnixSeconds);

        return CryptographicOperations.FixedTimeEquals(providedSignature, expectedSignature);
    }

    private static byte[] ComputeFileLinkSignature(byte[] secret, Guid fileId, long expiryUnixSeconds) =>
        HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes($"file:{fileId:N}:{expiryUnixSeconds}"));

    private async Task<byte[]> GetSecretAsync(CancellationToken cancellationToken)
    {
        if (_secret is not null)
            return _secret;

        await _secretLock.WaitAsync(cancellationToken);
        try
        {
            if (_secret is not null)
                return _secret;

            using var scope = scopeFactory.CreateScope();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();
            var machineSecretProvider = scope.ServiceProvider.GetRequiredService<IMachineSecretProvider>();

            // Миграция с более старой версии: секрет ещё в БД — переносим в DPAPI один раз (сохраняя
            // значение, чтобы уже выданные токены не протухли разом) и убираем из app_settings.
            var existing = await unitOfWork.AppSettings.GetAsync(AppSettingKeys.AuthTokenSecret, cancellationToken);
            if (existing?.Value is not null)
            {
                machineSecretProvider.ImportAuthTokenSecretIfMissing(Convert.FromBase64String(existing.Value));
                await unitOfWork.AppSettings.DeleteAsync(AppSettingKeys.AuthTokenSecret, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }

            _secret = machineSecretProvider.GetOrCreateAuthTokenSecret();
            return _secret;
        }
        finally
        {
            _secretLock.Release();
        }
    }
}
