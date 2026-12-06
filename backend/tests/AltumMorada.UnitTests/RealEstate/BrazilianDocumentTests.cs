using AltumMorada.Domain.Common;

namespace AltumMorada.UnitTests.RealEstate;

public class BrazilianDocumentTests
{
    [Theory]
    [InlineData("529.982.247-25", true)]
    [InlineData("52998224725", true)]
    [InlineData("52998224724", false)]
    [InlineData("111.111.111-11", false)]
    [InlineData("1234567890", false)]
    public void Validates_cpf(string cpf, bool valid) => Assert.Equal(valid, BrazilianDocument.IsValid(PersonType.Fisica, cpf));

    [Theory]
    [InlineData("11.222.333/0001-81", true)]
    [InlineData("11222333000181", true)]
    [InlineData("11222333000182", false)]
    [InlineData("00000000000000", false)]
    public void Validates_cnpj(string cnpj, bool valid) => Assert.Equal(valid, BrazilianDocument.IsValid(PersonType.Juridica, cnpj));

    [Fact]
    public void Cpf_is_not_accepted_as_cnpj() => Assert.False(BrazilianDocument.IsValid(PersonType.Juridica, "52998224725"));

    [Fact]
    public void Mask_keeps_only_first_and_last_digits()
    {
        var masked = BrazilianDocument.Mask("52998224725");
        Assert.StartsWith("529", masked);
        Assert.EndsWith("25", masked);
        Assert.DoesNotContain("982247", masked);
    }
}
