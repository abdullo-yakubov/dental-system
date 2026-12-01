using DentalLocal.Shared.Enums;

namespace DentalLocal.Client.Auth;

/// <summary>
/// Токен сессии хранится только в памяти WASM-приложения (не в localStorage/sessionStorage) — см. п.17 ТЗ:
/// перезагрузка страницы требует повторного входа по коду доступа.
/// </summary>
public sealed class AuthState
{
    public string? Token { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }

    /// <summary>
    /// true, если сервер сообщил, что вход выполнен ещё действующим дефолтным кодом доступа
    /// (см. LoginResponse.MustChangeCode). Пока не сброшено — MainLayout блокирует остальной UI
    /// принудительным экраном смены кода (см. п. A1.1 аудита безопасности).
    /// </summary>
    public bool MustChangeCode { get; private set; }

    /// <summary>Сотрудник, выбранный на втором уровне входа (см. п. A2.2/A2.3 плана аудита
    /// безопасности) — null, пока действует только станционный токен (общий PIN клиники).</summary>
    public Guid? UserId { get; private set; }
    public string? UserFullName { get; private set; }
    public UserRole? UserRole { get; private set; }

    public bool HasSelectedUser => UserId is not null;

    public bool IsAuthenticated => Token is not null && ExpiresAt is { } expiresAt && expiresAt > DateTimeOffset.UtcNow;

    public event Action? Changed;

    public void SetSession(string token, DateTimeOffset expiresAt, bool mustChangeCode = false)
    {
        Token = token;
        ExpiresAt = expiresAt;
        MustChangeCode = mustChangeCode;
        _unauthorizedHandled = false;
        Changed?.Invoke();
    }

    /// <summary>Токен переиздан с идентичностью после выбора плитки сотрудника (см. SelectUserCommand) —
    /// станционный токен заменяется на именной, старый становится недействителен на клиенте (сервер
    /// его тоже больше не использует для проверки прав, т.к. не несёт роли).</summary>
    public void SetIdentity(string token, DateTimeOffset expiresAt, Guid userId, string fullName, UserRole role)
    {
        Token = token;
        ExpiresAt = expiresAt;
        UserId = userId;
        UserFullName = fullName;
        UserRole = role;
        _unauthorizedHandled = false;
        Changed?.Invoke();
    }

    /// <summary>Сбрасывает только выбор сотрудника (не токен) — используется при автосбросе по
    /// таймауту бездействия (см. п. A2.2): рабочая станция остаётся разблокированной общим PIN,
    /// но для дальнейших действий нужно заново выбрать сотрудника и ввести личный PIN.</summary>
    public void ClearSelectedUser()
    {
        UserId = null;
        UserFullName = null;
        UserRole = null;
        Changed?.Invoke();
    }

    public void ConfirmCodeChanged()
    {
        MustChangeCode = false;
        Changed?.Invoke();
    }

    public void Clear()
    {
        Token = null;
        ExpiresAt = null;
        MustChangeCode = false;
        UserId = null;
        UserFullName = null;
        UserRole = null;
        Changed?.Invoke();
    }

    /// <summary>
    /// Single-flight обработка 401 (см. промпт 43 аудита): несколько параллельных запросов, у которых
    /// протух токен, получат 401 одновременно — без этой защёлки каждый из них дёрнул бы Clear() и
    /// событие Changed по кругу. Возвращает true только для первого вызова после успешного входа —
    /// вызывающий код (BearerTokenHandler) должен разлогинить пользователя тогда и только тогда.
    /// </summary>
    private bool _unauthorizedHandled;

    public bool TryHandleUnauthorizedOnce()
    {
        if (_unauthorizedHandled)
            return false;

        _unauthorizedHandled = true;
        Clear();
        return true;
    }
}
