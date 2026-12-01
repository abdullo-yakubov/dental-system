using DentalLocal.Application.Common;
using MediatR;

namespace DentalLocal.Application.Behaviors;

/// <summary>Проверяет право доступа для команд/запросов, помеченных <see cref="IAuthorizedRequest"/>,
/// до вызова хендлера (см. п. A2.4 плана аудита безопасности) — права живут в одном месте
/// (PermissionPolicy), а не размазаны по 20+ файлам эндпоинтов.</summary>
public sealed class AuthorizationBehavior<TRequest, TResponse>(ICurrentUser currentUser)
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull, IRequest<TResponse>, IAuthorizedRequest
    where TResponse : Result
{
    public Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        if (!PermissionPolicy.IsAllowed(currentUser.Role, request.RequiredPermission))
        {
            var error = Error.Forbidden("Auth.Forbidden", "Недостаточно прав для выполнения этого действия.");
            return Task.FromResult(CreateFailureResponse(error));
        }

        return next(cancellationToken);
    }

    private static TResponse CreateFailureResponse(Error error)
    {
        var responseType = typeof(TResponse);

        if (responseType == typeof(Result))
            return (TResponse)(object)Result.Failure(error);

        var valueType = responseType.GetGenericArguments()[0];
        var failureMethod = typeof(Result)
            .GetMethod(nameof(Result.Failure), 1, [typeof(Error)])!
            .MakeGenericMethod(valueType);

        return (TResponse)failureMethod.Invoke(null, [error])!;
    }
}
