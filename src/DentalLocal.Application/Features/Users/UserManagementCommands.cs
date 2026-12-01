using AutoMapper;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Enums;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Common;
using DentalLocal.Shared.Contracts.Auth;
using FluentValidation;
using MediatR;

namespace DentalLocal.Application.Features.Users;

// Управление сотрудниками — Admin-only (см. п. A2.5 плана аудита безопасности).

public sealed record GetAllUsersQuery : IQuery<IReadOnlyList<UserTileDto>>, IAuthorizedRequest
{
    public Permission RequiredPermission => Permission.ManageUsers;
}

public sealed class GetAllUsersQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    : IRequestHandler<GetAllUsersQuery, Result<IReadOnlyList<UserTileDto>>>
{
    public async Task<Result<IReadOnlyList<UserTileDto>>> Handle(GetAllUsersQuery request, CancellationToken cancellationToken)
    {
        var users = await unitOfWork.Users.GetAllAsync(cancellationToken);
        return Result.Success<IReadOnlyList<UserTileDto>>(mapper.Map<List<UserTileDto>>(users));
    }
}

public sealed record CreateUserCommand(string FullName, UserRole Role, string InitialPin)
    : ICommand<UserTileDto>, IAuthorizedRequest
{
    public Permission RequiredPermission => Permission.ManageUsers;
}

public sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Укажите ФИО сотрудника.");
        RuleFor(x => x.InitialPin)
            .NotEmpty().WithMessage("Введите личный код доступа.")
            .MinimumLength(DentalConstants.MinAccessCodeLength)
            .WithMessage($"Личный код должен содержать не менее {DentalConstants.MinAccessCodeLength} символов.")
            .Must(code => !AccessCodePolicy.IsWeak(code))
            .WithMessage("Этот код слишком простой (повторяющиеся или последовательные цифры). Выберите другой.");
    }
}

public sealed class CreateUserCommandHandler(IUnitOfWork unitOfWork, IMapper mapper)
    : IRequestHandler<CreateUserCommand, Result<UserTileDto>>
{
    public async Task<Result<UserTileDto>> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var user = User.Create(request.FullName, request.Role, PasswordHasher.Hash(request.InitialPin));

        await unitOfWork.Users.AddAsync(user, cancellationToken);
        await unitOfWork.AuditLogs.AddAsync(AuditLog.Create("USER_CREATED", "User", user.Id, null), cancellationToken);

        return Result.Success(mapper.Map<UserTileDto>(user));
    }
}

public sealed record SetUserActiveCommand(Guid UserId, bool IsActive) : ICommand, IAuthorizedRequest
{
    public Permission RequiredPermission => Permission.ManageUsers;
}

public sealed class SetUserActiveCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<SetUserActiveCommand, Result>
{
    public async Task<Result> Handle(SetUserActiveCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
            return Result.Failure(Error.NotFound("User.NotFound", "Сотрудник не найден."));

        if (request.IsActive) user.Activate();
        else user.Deactivate();

        await unitOfWork.AuditLogs.AddAsync(
            AuditLog.Create(request.IsActive ? "USER_ACTIVATED" : "USER_DEACTIVATED", "User", user.Id, null),
            cancellationToken);

        return Result.Success();
    }
}

public sealed record ResetUserPinCommand(Guid UserId, string NewPin) : ICommand, IAuthorizedRequest
{
    public Permission RequiredPermission => Permission.ManageUsers;
}

public sealed class ResetUserPinCommandValidator : AbstractValidator<ResetUserPinCommand>
{
    public ResetUserPinCommandValidator()
    {
        RuleFor(x => x.NewPin)
            .NotEmpty().WithMessage("Введите новый личный код доступа.")
            .MinimumLength(DentalConstants.MinAccessCodeLength)
            .WithMessage($"Личный код должен содержать не менее {DentalConstants.MinAccessCodeLength} символов.")
            .Must(code => !AccessCodePolicy.IsWeak(code))
            .WithMessage("Этот код слишком простой (повторяющиеся или последовательные цифры). Выберите другой.");
    }
}

public sealed class ResetUserPinCommandHandler(IUnitOfWork unitOfWork) : IRequestHandler<ResetUserPinCommand, Result>
{
    public async Task<Result> Handle(ResetUserPinCommand request, CancellationToken cancellationToken)
    {
        var user = await unitOfWork.Users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null)
            return Result.Failure(Error.NotFound("User.NotFound", "Сотрудник не найден."));

        user.SetPinHash(PasswordHasher.Hash(request.NewPin));

        await unitOfWork.AuditLogs.AddAsync(AuditLog.Create("USER_PIN_RESET", "User", user.Id, null), cancellationToken);

        return Result.Success();
    }
}
