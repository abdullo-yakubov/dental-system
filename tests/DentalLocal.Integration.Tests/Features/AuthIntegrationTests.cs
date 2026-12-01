using DentalLocal.Application.Features.Auth;
using DentalLocal.Integration.Tests.TestSupport;
using DentalLocal.Shared.Common;

namespace DentalLocal.Integration.Tests.Features;

[Collection(DatabaseCollection.Name)]
public class AuthIntegrationTests(DatabaseFixture fixture)
{
    [Fact]
    public async Task Login_DefaultAccessCode_ReturnsToken()
    {
        using var scope = fixture.CreateScope();
        var mediator = fixture.CreateMediator(scope);

        var result = await mediator.Send(new LoginCommand(DentalConstants.DefaultAccessCode));

        Assert.True(result.IsSuccess);
        Assert.False(string.IsNullOrWhiteSpace(result.Value.Token));
        Assert.True(result.Value.ExpiresAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Login_WrongCode_ReturnsValidationError()
    {
        using var scope = fixture.CreateScope();
        var mediator = fixture.CreateMediator(scope);

        var result = await mediator.Send(new LoginCommand("000000"));

        Assert.True(result.IsFailure);
        Assert.Equal("Auth.InvalidCode", result.Error.Code);
    }

    [Fact]
    public async Task ChangeAccessCode_SynchronizesEmployeePinWhenItSharedTheOldClinicPin()
    {
        using var scope = fixture.CreateScope();
        var mediator = fixture.CreateMediator(scope);
        const string newPin = "246810";

        try
        {
            var changeResult = await mediator.Send(
                new ChangeAccessCodeCommand(DentalConstants.DefaultAccessCode, newPin));

            Assert.True(changeResult.IsSuccess);

            var users = await mediator.Send(new GetActiveUsersQuery());
            Assert.True(users.IsSuccess);
            Assert.NotEmpty(users.Value);

            var selected = await mediator.Send(new SelectUserCommand(users.Value[0].Id, newPin));
            Assert.True(selected.IsSuccess);
        }
        finally
        {
            await mediator.Send(new ChangeAccessCodeCommand(newPin, DentalConstants.DefaultAccessCode));
        }
    }
}
