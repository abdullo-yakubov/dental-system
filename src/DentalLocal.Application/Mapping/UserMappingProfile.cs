using AutoMapper;
using DentalLocal.Domain.Entities;
using DentalLocal.Shared.Contracts.Auth;

namespace DentalLocal.Application.Mapping;

public sealed class UserMappingProfile : Profile
{
    public UserMappingProfile()
    {
        // Domain.Enums.UserRole и Shared.Enums.UserRole — те же значения, разные сборки (см. конвенцию
        // «Domain/Shared enum name clashes» в CLAUDE.md) — прямой cast по числовому значению.
        CreateMap<User, UserTileDto>()
            .ForCtorParam(nameof(UserTileDto.Role), opt => opt.MapFrom(u => (Shared.Enums.UserRole)(int)u.Role));
    }
}
