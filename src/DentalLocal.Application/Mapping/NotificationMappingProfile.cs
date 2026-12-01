using System.Text.Json;
using AutoMapper;
using DentalLocal.Domain.Entities;
using DentalLocal.Shared.Contracts.Notifications;
using DentalLocal.Shared.Enums;

namespace DentalLocal.Application.Mapping;

public sealed class NotificationMappingProfile : Profile
{
    public NotificationMappingProfile()
    {
        CreateMap<Notification, NotificationDto>()
            .ForCtorParam(nameof(NotificationDto.Type), opt => opt.MapFrom(n => (NotificationType)(short)n.Type))
            .ForCtorParam(nameof(NotificationDto.Severity), opt => opt.MapFrom(n => (NotificationSeverity)(short)n.Severity))
            .ForCtorParam(nameof(NotificationDto.MessageParams), opt => opt.MapFrom(n => Deserialize(n.MessageParamsJson)));
    }

    private static IReadOnlyList<string>? Deserialize(string? json) =>
        json is null ? null : JsonSerializer.Deserialize<List<string>>(json);
}
