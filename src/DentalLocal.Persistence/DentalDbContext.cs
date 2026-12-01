using System.Reflection;
using DentalLocal.Application.Common;
using DentalLocal.Domain.Entities;
using DentalLocal.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace DentalLocal.Persistence;

// === AGENT A ===
// ICurrentUser — необязательный (design-time DbContextFactory для `dotnet ef migrations` и часть
// юнит-тестов создают контекст без HTTP-конвейера, см. п. A2.6 плана аудита безопасности).
public class DentalDbContext(DbContextOptions<DentalDbContext> options, ICurrentUser? currentUser = null) : DbContext(options)
{
    public const string Schema = "dental";

    public DbSet<Patient> Patients => Set<Patient>();
    public DbSet<ProcedureCategory> ProcedureCategories => Set<ProcedureCategory>();
    public DbSet<Procedure> Procedures => Set<Procedure>();
    public DbSet<Visit> Visits => Set<Visit>();
    public DbSet<TreatmentItem> TreatmentItems => Set<TreatmentItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Debt> Debts => Set<Debt>();
    public DbSet<ToothState> ToothStates => Set<ToothState>();
    public DbSet<ToothStateHistory> ToothStateHistory => Set<ToothStateHistory>();
    public DbSet<ToothSurfaceHistory> ToothSurfaceHistory => Set<ToothSurfaceHistory>();
    public DbSet<Icd10Code> Icd10Codes => Set<Icd10Code>();
    public DbSet<Icd11Code> Icd11Codes => Set<Icd11Code>();
    public DbSet<PatientFile> PatientFiles => Set<PatientFile>();
    public DbSet<Appointment> Appointments => Set<Appointment>();
    public DbSet<BackupRecord> BackupRecords => Set<BackupRecord>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<Reminder> Reminders => Set<Reminder>();
    public DbSet<TreatmentPlan> TreatmentPlans => Set<TreatmentPlan>();
    public DbSet<TreatmentPlanItem> TreatmentPlanItems => Set<TreatmentPlanItem>();

    public DbSet<DiscountHistory> DiscountHistories => Set<DiscountHistory>();
    public DbSet<WaitingList> WaitingLists => Set<WaitingList>();
    public DbSet<Prescription> Prescriptions => Set<Prescription>();
    public DbSet<Warranty> Warranties => Set<Warranty>();
    public DbSet<DoctorSchedule> DoctorSchedules => Set<DoctorSchedule>();
    public DbSet<ClinicSchedule> ClinicSchedules => Set<ClinicSchedule>();
    public DbSet<PatientDebtView> PatientDebts => Set<PatientDebtView>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<ProcedureMaterialNorm> ProcedureMaterialNorms => Set<ProcedureMaterialNorm>();
    public DbSet<CashShift> CashShifts => Set<CashShift>();

    // === AGENT A ===
    public DbSet<User> Users => Set<User>();
    public DbSet<MaintenanceState> MaintenanceStates => Set<MaintenanceState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.HasPostgresExtension("pg_trgm");

        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());

        modelBuilder.Entity<PatientDebtView>(eb =>
        {
            eb.HasNoKey();
            eb.ToView("patient_debts");
        });

        base.OnModelCreating(modelBuilder);
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        foreach (var entry in ChangeTracker.Entries<Domain.Common.IImmutableRecord>())
        {
            if (entry.State == EntityState.Deleted)
                throw new InvalidOperationException(
                    $"Физическое удаление сущности «{entry.Entity.GetType().Name}» запрещено доменными правилами (см. п. O-6, 9.4, 9.6 ТЗ).");
        }

        // === AGENT A ===
        // Персонализированный аудит (см. п. A2.6 плана аудита безопасности) — централизованно, а не
        // в каждом отдельном обработчике: AuditLog.Create() не принимает UserId, чтобы ~20 разбросанных
        // по фичам мест не пришлось трогать по одному.
        foreach (var entry in ChangeTracker.Entries<AuditLog>())
        {
            if (entry.State == EntityState.Added)
                entry.Entity.SetUserIdIfMissing(currentUser?.UserId);
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
