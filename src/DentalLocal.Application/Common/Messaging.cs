using MediatR;

namespace DentalLocal.Application.Common;

/// <summary>Маркер команды — используется TransactionBehavior для оборачивания в транзакцию БД.</summary>
public interface ITransactionalRequest;

public interface ICommand : IRequest<Result>, ITransactionalRequest;

public interface ICommand<TResponse> : IRequest<Result<TResponse>>, ITransactionalRequest;

public interface IQuery<TResponse> : IRequest<Result<TResponse>>;

/// <summary>Маркер запроса/команды, требующего проверки роли — см. AuthorizationBehavior, п. A2.4
/// плана аудита безопасности. Реализуется вместе с IQuery/ICommand на той же записи команды.</summary>
public interface IAuthorizedRequest
{
    Permission RequiredPermission { get; }
}
