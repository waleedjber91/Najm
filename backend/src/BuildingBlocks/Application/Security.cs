namespace Najm.BuildingBlocks.Application;

/// <summary>Fixed role set for the MVP (no configurable RBAC yet).</summary>
public static class Roles
{
    public const string Customer = "Customer";
    public const string Employee = "Employee";
    public const string Admin = "Admin";
}

/// <summary>Authorization policy names shared by all modules.</summary>
public static class Policies
{
    public const string Customer = "Customer";
    public const string Employee = "Employee";
    public const string Admin = "Admin";
}

/// <summary>JWT claim names issued by the Identity module.</summary>
public static class NajmClaims
{
    public const string Subject = "sub";
    public const string Role = "role";
    public const string Mobile = "phone_number";
    public const string ClientApp = "app";
}

/// <summary>The authenticated caller of the current request.</summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    Guid? UserId { get; }

    string? MobileNumber { get; }

    /// <summary>The user id; throws if the request is not authenticated.</summary>
    Guid RequiredUserId { get; }
}
