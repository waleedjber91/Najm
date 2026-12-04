using System.Buffers.Text;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Najm.BuildingBlocks.Application;
using Najm.Modules.Identity.Domain;

namespace Najm.Modules.Identity.Application;

/// <summary>Holds the JWT signing key so token issuing and validation share it.</summary>
public sealed class JwtSigningKey(SymmetricSecurityKey key)
{
    public SymmetricSecurityKey Key { get; } = key;
}

public sealed record IssuedTokens(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    RefreshSession Session);

public sealed class TokenIssuer(IOptions<JwtOptions> options, JwtSigningKey signingKey)
{
    private readonly JsonWebTokenHandler _handler = new();

    public IssuedTokens Issue(User user, ClientApp app, DateTimeOffset now)
    {
        var jwt = options.Value;
        var accessExpiresAt = now + jwt.AccessTokenLifetime;

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = accessExpiresAt.UtcDateTime,
            SigningCredentials = new SigningCredentials(signingKey.Key, SecurityAlgorithms.HmacSha256),
            Subject = new ClaimsIdentity(
            [
                new Claim(NajmClaims.Subject, user.Id.ToString()),
                new Claim(NajmClaims.Role, user.RoleName),
                new Claim(NajmClaims.Mobile, user.MobileNumber),
                new Claim(NajmClaims.ClientApp, app.ToString()),
            ]),
        };

        var accessToken = _handler.CreateToken(descriptor);
        var refreshToken = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
        var session = RefreshSession.Create(user.Id, app, HashRefreshToken(refreshToken), now, jwt.RefreshTokenLifetime);

        return new IssuedTokens(accessToken, accessExpiresAt, refreshToken, session.ExpiresAt, session);
    }

    public static string HashRefreshToken(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
}
