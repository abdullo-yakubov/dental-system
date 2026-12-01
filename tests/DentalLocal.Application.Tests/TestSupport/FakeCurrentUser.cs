using DentalLocal.Application.Common;
using DentalLocal.Domain.Enums;

namespace DentalLocal.Application.Tests.TestSupport;

/// <summary>Фейк ICurrentUser (контракт агента A) для тестов хендлеров, пишущих AuditLog.UserId.</summary>
public sealed class FakeCurrentUser(Guid? userId = null, UserRole? role = null) : ICurrentUser
{
    public Guid? UserId { get; } = userId;
    public UserRole? Role { get; } = role;
}
