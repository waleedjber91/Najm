using Najm.Modules.Identity.Domain;

namespace Najm.UnitTests.Identity;

public class SignInPolicyTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void Unknown_number_can_register_only_through_customer_app()
    {
        Assert.True(User.CanSignIn(null, ClientApp.Customer));
        Assert.False(User.CanSignIn(null, ClientApp.Employee));
        Assert.False(User.CanSignIn(null, ClientApp.Admin));
    }

    [Theory]
    [InlineData(UserRole.Customer, ClientApp.Customer, true)]
    [InlineData(UserRole.Customer, ClientApp.Employee, false)]
    [InlineData(UserRole.Customer, ClientApp.Admin, false)]
    [InlineData(UserRole.Employee, ClientApp.Employee, true)]
    [InlineData(UserRole.Employee, ClientApp.Customer, false)]
    [InlineData(UserRole.Admin, ClientApp.Admin, true)]
    [InlineData(UserRole.Admin, ClientApp.Customer, false)]
    public void Each_app_admits_only_its_own_role(UserRole role, ClientApp app, bool expected)
    {
        var user = User.Create("+962791234567", role, Now);

        Assert.Equal(expected, User.CanSignIn(user, app));
    }
}
