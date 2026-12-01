namespace DentalLocal.Shared.Contracts.Auth;

public sealed record SelectUserRequest(Guid UserId, string PersonalPin);
