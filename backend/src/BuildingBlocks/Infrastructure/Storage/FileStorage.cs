using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Najm.BuildingBlocks.Infrastructure.Storage;

/// <summary>
/// Private object storage for uploaded files (photo evidence). Keys are opaque paths such as
/// <c>bookings/{bookingId}/{photoId}.jpg</c>. Files are never public: clients get short-lived signed URLs.
/// The local implementation writes to disk; a cloud provider (S3, Azure Blob…) can replace it in production.
/// </summary>
public interface IFileStorage
{
    Task SaveAsync(string key, Stream content, CancellationToken ct);

    /// <summary>The file, or null if it does not exist.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct);

    Task DeleteAsync(string key, CancellationToken ct);
}

public sealed class LocalFileStorage(string rootPath) : IFileStorage
{
    private readonly string _root = Path.GetFullPath(rootPath);

    public async Task SaveAsync(string key, Stream content, CancellationToken ct)
    {
        var path = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        await using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await content.CopyToAsync(file, ct);
        }

        File.Move(temp, path, overwrite: true);
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct)
    {
        var path = Resolve(key);
        return Task.FromResult<Stream?>(
            File.Exists(path) ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null);
    }

    public Task DeleteAsync(string key, CancellationToken ct)
    {
        var path = Resolve(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string Resolve(string key)
    {
        if (!FileKeys.IsValid(key))
        {
            throw new ArgumentException("Invalid storage key.", nameof(key));
        }

        var path = Path.GetFullPath(Path.Combine(_root, key));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid storage key.", nameof(key));
        }

        return path;
    }
}

public static class FileKeys
{
    /// <summary>Lower-case letters, digits, '-', '_', '.', and '/' separators; no empty or dot-only segments.</summary>
    public static bool IsValid(string? key) =>
        !string.IsNullOrEmpty(key)
        && key.Length <= 200
        && key.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-' or '_' or '.' or '/')
        && key.Split('/').All(segment => segment.Length > 0 && segment.Trim('.').Length > 0);
}

/// <summary>Creates and checks expiring HMAC-signed download URLs for stored files.</summary>
public sealed class SignedFileUrls(byte[] key, TimeProvider clock)
{
    public const string RoutePrefix = "/api/v1/files/";

    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(30);

    public string Create(string fileKey, TimeSpan? lifetime = null)
    {
        var expires = clock.GetUtcNow().Add(lifetime ?? DefaultLifetime).ToUnixTimeSeconds();
        return $"{RoutePrefix}{fileKey}?expires={expires}&sig={Sign(fileKey, expires)}";
    }

    public bool IsValid(string fileKey, long expires, string? signature)
    {
        if (signature is null || clock.GetUtcNow().ToUnixTimeSeconds() > expires)
        {
            return false;
        }

        var expected = Encoding.ASCII.GetBytes(Sign(fileKey, expires));
        return CryptographicOperations.FixedTimeEquals(expected, Encoding.ASCII.GetBytes(signature));
    }

    private string Sign(string fileKey, long expires)
    {
        var data = Encoding.UTF8.GetBytes($"{fileKey}\n{expires.ToString(CultureInfo.InvariantCulture)}");
        return Base64Url(HMACSHA256.HashData(key, data));
    }

    private static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>What an uploaded image really is, judged by its first bytes (not its file name or declared type).</summary>
public static class ImageSniffer
{
    public static (string ContentType, string Extension)? Detect(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return ("image/jpeg", "jpg");
        }

        if (header.Length >= 8 && header[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
        {
            return ("image/png", "png");
        }

        if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8))
        {
            return ("image/webp", "webp");
        }

        if (header.Length >= 12 && header[4..8].SequenceEqual("ftyp"u8))
        {
            var brand = Encoding.ASCII.GetString(header[8..12]);
            if (brand is "heic" or "heix" or "heim" or "heis" or "hevc" or "hevx" or "mif1" or "msf1")
            {
                return ("image/heic", "heic");
            }
        }

        return null;
    }

    public static string ContentTypeFor(string key) => Path.GetExtension(key) switch
    {
        ".jpg" => "image/jpeg",
        ".png" => "image/png",
        ".webp" => "image/webp",
        ".heic" => "image/heic",
        _ => "application/octet-stream",
    };
}

public static class StorageExtensions
{
    /// <summary>
    /// Registers file storage (local disk under <c>Storage:Local:RootPath</c>, default <c>App_Data/files</c>) and the
    /// URL signer (<c>Storage:UrlSigningKey</c>, at least 32 characters; random per run in Development).
    /// </summary>
    public static IHostApplicationBuilder AddNajmStorage(this IHostApplicationBuilder builder)
    {
        var root = builder.Configuration["Storage:Local:RootPath"];
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "files");
        }

        builder.Services.AddSingleton<IFileStorage>(new LocalFileStorage(root));

        var signingKey = builder.Configuration["Storage:UrlSigningKey"];
        byte[] key;
        if (!string.IsNullOrWhiteSpace(signingKey))
        {
            if (signingKey.Length < 32)
            {
                throw new InvalidOperationException("Storage:UrlSigningKey must be at least 32 characters.");
            }

            key = Encoding.UTF8.GetBytes(signingKey);
        }
        else if (builder.Environment.IsDevelopment())
        {
            key = RandomNumberGenerator.GetBytes(32);
        }
        else
        {
            throw new InvalidOperationException("Storage:UrlSigningKey must be configured.");
        }

        builder.Services.AddSingleton(sp => new SignedFileUrls(key, sp.GetRequiredService<TimeProvider>()));
        return builder;
    }

    /// <summary>Serves stored files to holders of a valid signed URL (no other authentication).</summary>
    public static IEndpointRouteBuilder MapSignedFiles(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(SignedFileUrls.RoutePrefix + "{**key}", async (
            string key, long? expires, string? sig, SignedFileUrls urls, IFileStorage storage, HttpContext http, CancellationToken ct) =>
        {
            if (!FileKeys.IsValid(key) || expires is null || !urls.IsValid(key, expires.Value, sig))
            {
                return Results.NotFound();
            }

            var stream = await storage.OpenReadAsync(key, ct);
            if (stream is null)
            {
                return Results.NotFound();
            }

            http.Response.Headers.CacheControl = "private, max-age=600";
            http.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return Results.Stream(stream, ImageSniffer.ContentTypeFor(key));
        })
        .AllowAnonymous()
        .ExcludeFromDescription();
        return endpoints;
    }
}
