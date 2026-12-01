using DentalLocal.Shared.Enums;

namespace DentalLocal.Shared.Contracts.Auth;

/// <summary>Плитка сотрудника на экране выбора (см. п. A2.2 плана аудита безопасности).</summary>
public sealed record UserTileDto(Guid Id, string FullName, UserRole Role);
