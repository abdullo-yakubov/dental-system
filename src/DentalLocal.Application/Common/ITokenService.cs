namespace DentalLocal.Application.Common;

/// <summary>
/// Разобранная и криптографически проверенная полезная нагрузка bearer-токена (см. п. A2.3 плана
/// аудита безопасности). <see cref="UserId"/>/<see cref="Role"/> отсутствуют для «станционного» токена,
/// выданного общим PIN клиники до выбора конкретного сотрудника (см. [[0003-single-pin-to-users]]).
/// </summary>
public sealed record TokenPrincipal(Guid? UserId, string? Role);

/// <summary>Выпуск и проверка локального bearer-токена сессии (см. п.11, 17 ТЗ).</summary>
public interface ITokenService
{
    /// <summary>Токен уровня рабочей станции — без идентичности сотрудника. Выдаётся общим PIN
    /// клиники (см. LoginCommand); используется до того, как сотрудник выбран на экране плиток
    /// (см. п. A2.2).</summary>
    Task<(string Token, DateTimeOffset ExpiresAt)> IssueAsync(CancellationToken cancellationToken = default);

    /// <summary>Токен с идентичностью конкретного сотрудника — выдаётся после выбора плитки и ввода
    /// личного PIN (см. SelectUserCommand, п. A2.3).</summary>
    Task<(string Token, DateTimeOffset ExpiresAt)> IssueForUserAsync(Guid userId, string role, CancellationToken cancellationToken = default);

    /// <summary>Проверяет подпись и срок действия токена и возвращает разобранную полезную нагрузку,
    /// либо null, если токен недействителен (истёк/подделан/повреждён).</summary>
    Task<TokenPrincipal?> ValidateAndParseAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>
    /// Короткоживущая подпись для доступа к файлу пациента по прямой ссылке (например, из
    /// &lt;img src&gt;, который не может передать заголовок Authorization) — см. промпт 11 аудита:
    /// файлы больше не отдаются анонимно через PhysicalFileProvider.
    /// </summary>
    Task<(string Signature, DateTimeOffset ExpiresAt)> IssueFileLinkAsync(Guid fileId, CancellationToken cancellationToken = default);

    Task<bool> ValidateFileLinkAsync(Guid fileId, long expiryUnixSeconds, string signature, CancellationToken cancellationToken = default);
}
