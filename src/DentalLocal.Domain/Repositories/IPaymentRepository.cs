using DentalLocal.Domain.Entities;

namespace DentalLocal.Domain.Repositories;

public interface IPaymentRepository : IRepository<Payment>
{
    Task<IReadOnlyList<Payment>> GetByPatientIdAsync(Guid patientId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Payment>> GetByVisitIdAsync(Guid visitId, CancellationToken cancellationToken = default);

    /// <summary>Платежи (включая сторно-записи) в интервале — основа отчёта кассовой смены (см. Agent C, C3.1).</summary>
    Task<IReadOnlyList<Payment>> GetByDateRangeAsync(DateTimeOffset from, DateTimeOffset to, CancellationToken cancellationToken = default);
}
