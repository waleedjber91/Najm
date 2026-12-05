namespace Najm.Modules.Catalog.Domain;

/// <summary>
/// Vehicle make logos are public brand pictures: they are served without sign-in from
/// <c>/api/v1/catalog/logos/…</c> and may be cached for good, because a new upload always gets a new key.
/// </summary>
public static class VehicleMakeLogos
{
    public const string KeyPrefix = "catalog/makes/";

    public const string RoutePrefix = "/api/v1/catalog/logos/";

    /// <summary>Largest accepted logo file.</summary>
    public const int MaxBytes = 512 * 1024;

    public static string Key(Guid makeId, Guid fileId, string extension) => $"{KeyPrefix}{makeId:N}/{fileId:N}.{extension}";

    public static string? UrlFor(string? key) => key is null ? null : RoutePrefix + key[KeyPrefix.Length..];
}
