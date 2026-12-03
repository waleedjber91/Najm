using System.Security.Cryptography;
using System.Text;

namespace Najm.Modules.Identity.Application;

public sealed record OtpMessage(string MobileNumber, string Code, string Language);

public sealed record OtpSendResult(bool Succeeded, string? ProviderReference = null);

/// <summary>Delivers OTP codes (WhatsApp via Hivouch in production). Implementations must never log the code.</summary>
public interface IOtpSender
{
    Task<OtpSendResult> SendAsync(OtpMessage message, CancellationToken cancellationToken);
}

public interface IOtpCodeGenerator
{
    string Generate(int length);
}

public sealed class RandomOtpCodeGenerator : IOtpCodeGenerator
{
    public string Generate(int length)
    {
        var builder = new StringBuilder(length);
        for (var i = 0; i < length; i++)
        {
            builder.Append((char)('0' + RandomNumberGenerator.GetInt32(10)));
        }

        return builder.ToString();
    }
}

/// <summary>Development/testing only: always issues the configured fixed code.</summary>
public sealed class FixedOtpCodeGenerator(string code) : IOtpCodeGenerator
{
    public string Generate(int length) => code;
}

/// <summary>Keyed (HMAC-SHA256) hashing of OTP codes, bound to the challenge id.</summary>
public sealed class OtpHasher(byte[] key)
{
    public string Hash(Guid challengeId, string code)
    {
        var payload = Encoding.UTF8.GetBytes(challengeId.ToString("N") + ":" + code);
        return Convert.ToHexString(HMACSHA256.HashData(key, payload));
    }

    public bool Matches(Guid challengeId, string code, string expectedHash)
    {
        var actual = Convert.FromHexString(Hash(challengeId, NormalizeDigits(code)));
        var expected = Convert.FromHexString(expectedHash);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    /// <summary>Accepts codes typed with Arabic-Indic digits.</summary>
    private static string NormalizeDigits(string code)
    {
        var builder = new StringBuilder(code.Length);
        foreach (var ch in code.Trim())
        {
            builder.Append(char.IsDigit(ch)
                ? (char)('0' + (int)char.GetNumericValue(ch))
                : ch);
        }

        return builder.ToString();
    }
}
