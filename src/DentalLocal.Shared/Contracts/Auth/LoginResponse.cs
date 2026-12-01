namespace DentalLocal.Shared.Contracts.Auth;

/// <summary>
/// <see cref="MustChangeCode"/> — true, если вход выполнен ещё действующим дефолтным кодом доступа
/// (см. п. A1.1 аудита безопасности: инсталлятор не должен выпускать систему с дефолтами). Клиент
/// обязан заблокировать остальной UI до смены кода — см. AuthState/MainLayout.
/// </summary>
public sealed record LoginResponse(string Token, DateTimeOffset ExpiresAt, bool MustChangeCode);
