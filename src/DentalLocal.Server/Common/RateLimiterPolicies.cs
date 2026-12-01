namespace DentalLocal.Server.Common;

public static class RateLimiterPolicies
{
    public const string Login = "login";

    // Тот же порядок величины лимита, что и у логина (см. п. A1.3 аудита безопасности) — подбор
    // recovery-кода или PIN для его генерации не должен быть дешевле подбора самого PIN.
    public const string Recovery = "recovery";
}
