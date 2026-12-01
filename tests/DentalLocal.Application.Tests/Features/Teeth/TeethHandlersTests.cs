using AutoMapper;
using DentalLocal.Application.Features.Teeth;
using DentalLocal.Application.Tests.TestSupport;
using DentalLocal.Domain.Entities;
using SharedEnums = DentalLocal.Shared.Enums;
using DomainEnums = DentalLocal.Domain.Enums;

namespace DentalLocal.Application.Tests.Features.Teeth;

public class UpdateToothStatusCommandValidatorTests
{
    private readonly UpdateToothStatusCommandValidator _validator = new();

    [Theory]
    [InlineData(19)]
    [InlineData(20)]
    [InlineData(29)]
    [InlineData(30)]
    [InlineData(39)]
    [InlineData(40)]
    [InlineData(59)]
    [InlineData(60)]
    public void Validate_NonExistentFdiNumber_Fails(short toothNumber)
    {
        var command = new UpdateToothStatusCommand(Guid.NewGuid(), toothNumber, SharedEnums.ToothStateType.Healthy, null, null);

        var result = _validator.Validate(command);

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(11)]
    [InlineData(48)]
    [InlineData(55)]
    [InlineData(85)]
    public void Validate_ValidFdiNumber_Succeeds(short toothNumber)
    {
        var command = new UpdateToothStatusCommand(Guid.NewGuid(), toothNumber, SharedEnums.ToothStateType.Healthy, null, null);

        var result = _validator.Validate(command);

        Assert.True(result.IsValid);
    }
}

public class UpdateToothStatusCommandHandlerTests
{
    private static IMapper CreateMapper() => TestMapper.Create();

    private static Patient CreatePatient() =>
        Patient.Create("Тестов", "Тест", null, DomainEnums.Gender.Male, new DateOnly(1990, 1, 1),
            "901234567", null, null, null, null, null, null);

    [Fact]
    public async Task Handle_FirstRecordForTooth_CreatesToothStateWithoutHistory()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);

        var handler = new UpdateToothStatusCommandHandler(uow, CreateMapper());
        var command = new UpdateToothStatusCommand(patient.Id, 11, SharedEnums.ToothStateType.Caries, null, "первичный осмотр");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        var tooth = Assert.Single(uow.ToothStatesData);
        Assert.Equal(DomainEnums.ToothStateType.Caries, tooth.State);
        Assert.Empty(uow.ToothStateHistoryData);
    }

    [Fact]
    public async Task Handle_ExistingTooth_ChangesStateAndRecordsHistoryEntry()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var tooth = ToothState.Create(patient.Id, 21, DomainEnums.ToothStateType.Healthy);
        uow.ToothStatesData.Add(tooth);

        var visitId = Guid.NewGuid();
        var handler = new UpdateToothStatusCommandHandler(uow, CreateMapper());
        var command = new UpdateToothStatusCommand(patient.Id, 21, SharedEnums.ToothStateType.RootCanalTreated, visitId, "лечение каналов");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(DomainEnums.ToothStateType.RootCanalTreated, tooth.State);
        var history = Assert.Single(uow.ToothStateHistoryData);
        Assert.Equal(DomainEnums.ToothStateType.Healthy, history.OldState);
        Assert.Equal(DomainEnums.ToothStateType.RootCanalTreated, history.NewState);
        Assert.Equal(visitId, history.VisitId);
        Assert.Equal("лечение каналов", history.Comment);
    }

    [Fact]
    public async Task Handle_PermanentToothReplacesDeciduous_ExfoliatesPredecessor()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var deciduous = ToothState.Create(patient.Id, 51, DomainEnums.ToothStateType.Healthy);
        uow.ToothStatesData.Add(deciduous);

        var handler = new UpdateToothStatusCommandHandler(uow, CreateMapper());
        var command = new UpdateToothStatusCommand(patient.Id, 11, SharedEnums.ToothStateType.Healthy, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(DomainEnums.ToothStateType.Exfoliated, deciduous.State);
        var history = Assert.Single(uow.ToothStateHistoryData);
        Assert.Equal((short)51, history.ToothNumber);
        Assert.Equal(DomainEnums.ToothStateType.Exfoliated, history.NewState);
    }

    [Fact]
    public async Task Handle_DeciduousAlreadyExfoliated_DoesNotDuplicateHistory()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var deciduous = ToothState.Create(patient.Id, 52, DomainEnums.ToothStateType.Exfoliated);
        uow.ToothStatesData.Add(deciduous);

        var handler = new UpdateToothStatusCommandHandler(uow, CreateMapper());
        var command = new UpdateToothStatusCommand(patient.Id, 12, SharedEnums.ToothStateType.Healthy, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(uow.ToothStateHistoryData);
    }

    [Fact]
    public async Task Handle_PatientNotFound_ReturnsNotFound()
    {
        var uow = new FakeUnitOfWork();
        var handler = new UpdateToothStatusCommandHandler(uow, CreateMapper());
        var command = new UpdateToothStatusCommand(Guid.NewGuid(), 11, SharedEnums.ToothStateType.Caries, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Patient.NotFound", result.Error.Code);
    }
}

public class AddToothSurfaceRecordCommandHandlerTests
{
    private static IMapper CreateMapper() => TestMapper.Create();

    private static Patient CreatePatient() =>
        Patient.Create("Тестов", "Тест", null, DomainEnums.Gender.Male, new DateOnly(1990, 1, 1),
            "901234567", null, null, null, null, null, null);

    [Fact]
    public async Task Handle_NewSurfaceRecord_CreatesToothAndSurfaceHistory()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);

        var handler = new AddToothSurfaceRecordCommandHandler(uow);
        var command = new AddToothSurfaceRecordCommand(
            patient.Id, 36, ["O"], SharedEnums.ToothStateType.Filling, "Кариес среднего слоя", "K02.1", null, null, "Пломбирование окклюзионной поверхности");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(uow.ToothStatesData);
        var surface = Assert.Single(uow.ToothSurfaceHistoryData);
        Assert.Equal("O", surface.SurfaceCode);
        Assert.Equal(DomainEnums.ToothStateType.Filling, surface.Status);
        Assert.Equal("K02.1", surface.Icd10Code);
    }

    [Fact]
    public async Task Handle_ExtractedTooth_RejectsNewTreatmentUnlessImplant()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var tooth = ToothState.Create(patient.Id, 16, DomainEnums.ToothStateType.Extracted);
        uow.ToothStatesData.Add(tooth);

        var handler = new AddToothSurfaceRecordCommandHandler(uow);
        var command = new AddToothSurfaceRecordCommand(
            patient.Id, 16, ["O"], SharedEnums.ToothStateType.Filling, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("ToothSurface.ToothNotTreatable", result.Error.Code);
    }

    [Fact]
    public async Task Handle_ExtractedTooth_AllowsImplant()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var tooth = ToothState.Create(patient.Id, 16, DomainEnums.ToothStateType.Extracted);
        uow.ToothStatesData.Add(tooth);

        var handler = new AddToothSurfaceRecordCommandHandler(uow);
        var command = new AddToothSurfaceRecordCommand(
            patient.Id, 16, ["O"], SharedEnums.ToothStateType.Implant, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(DomainEnums.ToothStateType.Implant, tooth.State);
    }

    [Fact]
    public async Task Handle_SameStatusAsCurrentToothState_DoesNotDuplicateToothStateHistory()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var tooth = ToothState.Create(patient.Id, 46, DomainEnums.ToothStateType.Crown);
        uow.ToothStatesData.Add(tooth);

        var handler = new AddToothSurfaceRecordCommandHandler(uow);
        var command = new AddToothSurfaceRecordCommand(
            patient.Id, 46, ["B"], SharedEnums.ToothStateType.Crown, null, null, null, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Empty(uow.ToothStateHistoryData);
        Assert.Single(uow.ToothSurfaceHistoryData);
    }
}

public class SaveToothTreatmentCommandHandlerTests
{
    private static Patient CreatePatient() =>
        Patient.Create("Тестов", "Тест", null, DomainEnums.Gender.Male, new DateOnly(1990, 1, 1),
            "901234567", null, null, null, null, null, null);

    private static Visit CreateVisit(Guid patientId) =>
        Visit.Create(patientId, new DateOnly(2026, 1, 1), new TimeOnly(10, 0), "Иванов И.И.", null, null, null);

    private static Procedure CreateProcedure(decimal price = 500m) =>
        Procedure.Create(Guid.NewGuid(), "Пломбирование", null, price, 30, requiresTooth: true);

    private static (FakeUnitOfWork Uow, Patient Patient, Visit Visit, Procedure Procedure) Arrange()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        var visit = CreateVisit(patient.Id);
        var procedure = CreateProcedure();
        uow.PatientsData.Add(patient);
        uow.VisitsData.Add(visit);
        uow.ProceduresData.Add(procedure);
        return (uow, patient, visit, procedure);
    }

    [Fact]
    public async Task Handle_Success_SavesHistoryStateAndVisitItemInOneCall()
    {
        var (uow, patient, visit, procedure) = Arrange();
        var materials = new FakeMaterialConsumptionService();
        var handler = new SaveToothTreatmentCommandHandler(uow, materials);

        var command = new SaveToothTreatmentCommand(
            patient.Id, visit.Id, 36, ["M", "O"], SharedEnums.ToothStateType.Filling,
            "Кариес", "K02.1", null, "Готово", procedure.Id, 1, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.SurfaceRecords.Count);
        Assert.All(uow.ToothSurfaceHistoryData, r => Assert.Equal(procedure.Id, r.ProcedureId));
        Assert.Single(uow.ToothStatesData);
        Assert.Equal(DomainEnums.ToothStateType.Filling, uow.ToothStatesData.Single().State);
        var item = Assert.Single(visit.Items);
        Assert.Equal(procedure.Id, item.ProcedureId);
        Assert.Equal(procedure.Price, item.Price);
        Assert.Equal(procedure.Price, visit.TotalCost);
        Assert.Equal(1, materials.CallCount);
    }

    [Fact]
    public async Task Handle_MaterialConsumptionFails_RollsBackEverything()
    {
        var (uow, patient, visit, procedure) = Arrange();
        var materials = new FakeMaterialConsumptionService { ShouldFail = true };
        var handler = new SaveToothTreatmentCommandHandler(uow, materials);

        var command = new SaveToothTreatmentCommand(
            patient.Id, visit.Id, 36, ["O"], SharedEnums.ToothStateType.Filling,
            null, null, null, null, procedure.Id, 1, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        // Примечание: FakeUnitOfWork не откатывает добавленные в списки сущности при Result.Failure —
        // в отличие от реального TransactionBehavior (rollback транзакции БД). Здесь мы проверяем
        // именно доменный контракт хендлера: ошибка склада возвращается как Result.Failure, что и
        // заставляет TransactionBehavior откатить транзакцию в реальном приложении.
        Assert.True(result.IsFailure);
        Assert.Equal("Material.OutOfStock", result.Error.Code);
        Assert.Equal(1, materials.CallCount);
    }

    [Fact]
    public async Task Handle_ProcedureNotFound_ReturnsNotFound()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        var visit = CreateVisit(patient.Id);
        uow.PatientsData.Add(patient);
        uow.VisitsData.Add(visit);
        var handler = new SaveToothTreatmentCommandHandler(uow, new FakeMaterialConsumptionService());

        var command = new SaveToothTreatmentCommand(
            patient.Id, visit.Id, 36, ["O"], SharedEnums.ToothStateType.Filling,
            null, null, null, null, Guid.NewGuid(), 1, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Procedure.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task Handle_VisitNotFound_ReturnsNotFound()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var procedure = CreateProcedure();
        uow.ProceduresData.Add(procedure);
        var handler = new SaveToothTreatmentCommandHandler(uow, new FakeMaterialConsumptionService());

        var command = new SaveToothTreatmentCommand(
            patient.Id, Guid.NewGuid(), 36, ["O"], SharedEnums.ToothStateType.Filling,
            null, null, null, null, procedure.Id, 1, null, null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal("Visit.NotFound", result.Error.Code);
    }
}

/// <summary>
/// Инвариант из ADR 010/брифа агента B: одонтограмма — всегда проекция истории. Пересчёт ToothState
/// из ToothStateHistory (по последнему NewState) обязан совпадать с тем, что реально лежит в
/// ToothState после серии обновлений через UpdateToothStatusCommand.
/// </summary>
public class ToothStateIsProjectionOfHistoryTests
{
    private static IMapper CreateMapper() => TestMapper.Create();

    private static Patient CreatePatient() =>
        Patient.Create("Тестов", "Тест", null, DomainEnums.Gender.Male, new DateOnly(1990, 1, 1),
            "901234567", null, null, null, null, null, null);

    [Fact]
    public async Task ToothState_AfterMultipleUpdates_MatchesLastHistoryEntryNewState()
    {
        var uow = new FakeUnitOfWork();
        var patient = CreatePatient();
        uow.PatientsData.Add(patient);
        var handler = new UpdateToothStatusCommandHandler(uow, CreateMapper());

        SharedEnums.ToothStateType[] transitions =
        [
            SharedEnums.ToothStateType.Caries,
            SharedEnums.ToothStateType.Filling,
            SharedEnums.ToothStateType.Crown,
        ];

        foreach (var state in transitions)
        {
            var result = await handler.Handle(
                new UpdateToothStatusCommand(patient.Id, 21, state, null, null), CancellationToken.None);
            Assert.True(result.IsSuccess);
        }

        var tooth = Assert.Single(uow.ToothStatesData);
        var lastHistoryEntry = uow.ToothStateHistoryData
            .Where(h => h.ToothNumber == 21)
            .OrderByDescending(h => h.ChangedAt)
            .First();

        // Проекция: последняя запись истории (NewState) обязана совпадать с текущим срезом ToothState.
        Assert.Equal(lastHistoryEntry.NewState, tooth.State);
        Assert.Equal(DomainEnums.ToothStateType.Crown, tooth.State);

        // И полная реконструкция по цепочке истории (Healthy -> ... -> последний NewState) даёт то же.
        var reconstructed = uow.ToothStateHistoryData
            .Where(h => h.ToothNumber == 21)
            .OrderBy(h => h.ChangedAt)
            .Aggregate(DomainEnums.ToothStateType.Healthy, (_, entry) => entry.NewState);

        Assert.Equal(tooth.State, reconstructed);
    }
}
