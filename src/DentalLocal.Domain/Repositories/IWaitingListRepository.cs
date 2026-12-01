using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface IWaitingListRepository : IRepository<WaitingList>
{
    Task<IReadOnlyList<WaitingList>> GetAllAsync(string? status, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<WaitingList>> GetByPatientIdAsync(Guid patientId, CancellationToken cancellationToken = default);

    /// <summary>Записи со статусом "Waiting", у которых освободившаяся дата попадает в желаемый диапазон
    /// (и, если задана процедура, совпадает с ней) — см. Agent C, C2.6: автоподбор кандидатов при отмене
    /// визита. WaitingList не хранит врача, поэтому подбор идёт только по дате/процедуре.</summary>
    Task<IReadOnlyList<WaitingList>> GetCandidatesForDateAsync(
        DateOnly date, Guid? procedureId, CancellationToken cancellationToken = default);
}
