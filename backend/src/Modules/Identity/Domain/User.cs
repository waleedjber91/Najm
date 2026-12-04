using Najm.BuildingBlocks.Application;

namespace Najm.Modules.Identity.Domain;

public enum UserRole
{
    Customer,
    Employee,
    Admin,
}

public enum UserStatus
{
    Active,
    Disabled,
}

/// <summary>The app a user is signing in from. Each app only admits its own role.</summary>
public enum ClientApp
{
    Customer,
    Employee,
    Admin,
}

public sealed class User
{
    private User() { }

    public Guid Id { get; private set; }

    /// <summary>E.164 normalized mobile number; unique.</summary>
    public string MobileNumber { get; private set; } = null!;

    public UserRole Role { get; private set; }

    public UserStatus Status { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public string RoleName => Role switch
    {
        UserRole.Customer => Roles.Customer,
        UserRole.Employee => Roles.Employee,
        UserRole.Admin => Roles.Admin,
        _ => throw new InvalidOperationException($"Unknown role {Role}."),
    };

    public static User Create(string normalizedMobile, UserRole role, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(now),
        MobileNumber = normalizedMobile,
        Role = role,
        Status = UserStatus.Active,
        CreatedAt = now,
        UpdatedAt = now,
    };

    public void SetStatus(UserStatus status, DateTimeOffset now)
    {
        Status = status;
        UpdatedAt = now;
    }

    /// <summary>
    /// Whether this (possibly not yet registered) user may sign in to <paramref name="app"/>.
    /// Customers self-register; employees and admins must already exist (created by an admin).
    /// </summary>
    public static bool CanSignIn(User? user, ClientApp app) => app switch
    {
        ClientApp.Customer => user is null || user is { Role: UserRole.Customer, Status: UserStatus.Active },
        ClientApp.Employee => user is { Role: UserRole.Employee, Status: UserStatus.Active },
        ClientApp.Admin => user is { Role: UserRole.Admin, Status: UserStatus.Active },
        _ => false,
    };
}
