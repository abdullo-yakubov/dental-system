using AutoMapper;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Domain.Repositories;
using DentalLocal.Shared.Contracts.Auth;
using FluentValidation;
using MediatR;

namespace DentalLocal.Application.Features.Auth;

// Список плиток для экрана выбора сотрудника (см. п. A2.2 плана аудита безопасности) — вызывается
// уже под станционным Bearer-токеном (общий PIN клиники), но ещё без идентичности конкретного
// сотрудника, поэтому это обычный (неавторизуемый по роли) запрос.
public sealed record GetActiveUsersQuery : IQuery<IReadOnlyList<UserTileDto>>;

public sealed class GetActiveUsersQueryHandler(IUnitOfWork unitOfWork, IMapper mapper)
    : IRequestHandler<GetActiveUsersQuery, Result<IReadOnlyList<UserTileDto>>>
{
    public async Task<Result<IReadOnlyList<UserTileDto>>> Handle(GetActiveUsersQuery request, CancellationToken cancellationToken)
    {
        var users = await unitOfWork.Users.GetActiveAsync(cancellationToken);
        return Result.Success<IReadOnlyList<UserTileDto>>(mapper.Map<List<UserTileDto>>(users));
    }
}

// Второй уровень входа — плитка сотрудника + личный PIN (см. п. A2.2/A2.3). Переиспользует тот же
// ILoginAttemptTracker, что и вход по общему PIN: подбор личного PIN не должен быть дешевле подбора
// общего.
public sealed record SelectUserCommand(Guid UserId, string PersonalPin) : IRequest<Result<SelectUserResponse>>;

public sealed class SelectUserCommandValidator : AbstractValidator<SelectUserCommand>
{
    public SelectUserCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.PersonalPin).NotEmpty().WithMessage("Введите личный код доступа.");
    }
}

public sealed class SelectUserCommandHandler(
    IUnitOfWork unitOfWork,
    ITokenService tokenService,
    ILoginAttemptTracker attemptTracker,
    IMapper mapper) : IRequestHandler<SelectUserCommand, Result<SelectUserResponse>>
{
    public async Task<Result<SelectUserResponse>> Handle(SelectUserCommand request, CancellationToken cancellationToken)
    {
        if (attemptTracker.IsLockedOut(out var remainingSeconds))
        {
            return Result.Failure<SelectUserResponse>(
                Error.Forbidden("Auth.LockedOut", $"Слишком много неверных попыток. Повторите через {remainingSeconds} сек."));
        }

        var user = await unitOfWork.Users.GetByIdAsync(request.UserId, cancellationToken);
        if (user is null || !user.IsActive || !PasswordHasher.Verify(request.PersonalPin, user.PinHash))
        {
            attemptTracker.RegisterFailure();
            await unitOfWork.AuditLogs.AddAsync(
                AuditLog.Create("LOGIN_USER_SELECT_FAILED", "User", request.UserId, null),
                cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);

            return Result.Failure<SelectUserResponse>(Error.Validation("Auth.InvalidCode", "Неверный личный код доступа."));
        }

        attemptTracker.Reset();

        var (token, expiresAt) = await tokenService.IssueForUserAsync(user.Id, user.Role.ToString(), cancellationToken);

        await unitOfWork.AuditLogs.AddAsync(AuditLog.Create("LOGIN_USER_SELECTED", "User", user.Id, null), cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var role = mapper.Map<UserTileDto>(user).Role;
        return new SelectUserResponse(token, expiresAt, user.Id, user.FullName, role);
    }
}
