using System.Text;
using Najm.Modules.Identity.Application;

namespace Najm.UnitTests.Identity;

public class OtpHasherTests
{
    private readonly OtpHasher _hasher = new(Encoding.UTF8.GetBytes("unit-test-key-unit-test-key-1234"));
    private readonly Guid _challengeId = Guid.NewGuid();

    [Fact]
    public void Hash_does_not_contain_the_code()
    {
        var hash = _hasher.Hash(_challengeId, "123456");

        Assert.DoesNotContain("123456", hash, StringComparison.Ordinal);
    }

    [Fact]
    public void Matches_same_code_only()
    {
        var hash = _hasher.Hash(_challengeId, "123456");

        Assert.True(_hasher.Matches(_challengeId, "123456", hash));
        Assert.True(_hasher.Matches(_challengeId, " 123456 ", hash));
        Assert.False(_hasher.Matches(_challengeId, "654321", hash));
    }

    [Fact]
    public void Accepts_code_typed_with_arabic_indic_digits()
    {
        var hash = _hasher.Hash(_challengeId, "123456");

        Assert.True(_hasher.Matches(_challengeId, "١٢٣٤٥٦", hash));
    }

    [Fact]
    public void Hash_is_bound_to_the_challenge()
    {
        var hash = _hasher.Hash(_challengeId, "123456");

        Assert.False(_hasher.Matches(Guid.NewGuid(), "123456", hash));
    }

    [Fact]
    public void Random_generator_produces_numeric_codes_of_requested_length()
    {
        var code = new RandomOtpCodeGenerator().Generate(6);

        Assert.Equal(6, code.Length);
        Assert.All(code, ch => Assert.InRange(ch, '0', '9'));
    }
}
