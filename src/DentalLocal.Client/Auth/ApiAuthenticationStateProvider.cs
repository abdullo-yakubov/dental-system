using System.Security.Claims;
using Microsoft.AspNetCore.Components.Authorization;

namespace DentalLocal.Client.Auth;

public sealed class ApiAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly AuthState _authState;
    private static readonly ClaimsPrincipal Anonymous = new(new ClaimsIdentity());

    public ApiAuthenticationStateProvider(AuthState authState)
    {
        _authState = authState;
        _authState.Changed += () => NotifyAuthenticationStateChanged(Task.FromResult(BuildState()));
    }

    public override Task<AuthenticationState> GetAuthenticationStateAsync() => Task.FromResult(BuildState());

    private AuthenticationState BuildState()
    {
        if (!_authState.IsAuthenticated)
            return new AuthenticationState(Anonymous);

        // Claims строятся из реальной идентичности токена (см. п. A2.3 плана аудита безопасности),
        // а не захардкоженного "doctor" — до выбора сотрудника (станционный токен) заявок кроме факта
        // аутентификации нет, ClaimTypes.Role появляется только после SelectUserCommand.
        var claims = new List<Claim>();
        if (_authState.UserFullName is { } fullName)
            claims.Add(new Claim(ClaimTypes.Name, fullName));
        if (_authState.UserRole is { } role)
            claims.Add(new Claim(ClaimTypes.Role, role.ToString()));

        var identity = new ClaimsIdentity(claims, authenticationType: "ApiToken");
        return new AuthenticationState(new ClaimsPrincipal(identity));
    }
}
