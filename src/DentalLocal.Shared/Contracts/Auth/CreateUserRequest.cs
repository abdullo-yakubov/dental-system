using DentalLocal.Shared.Enums;

namespace DentalLocal.Shared.Contracts.Auth;

public sealed record CreateUserRequest(string FullName, UserRole Role, string InitialPin);

public sealed record SetUserActiveRequest(bool IsActive);

public sealed record ResetUserPinRequest(string NewPin);
