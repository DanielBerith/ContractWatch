using ContractWatch.Domain.Common;

namespace ContractWatch.UnitTests.Domain;

public class ValueObjectTests
{
    [Fact]
    public void Auto_renewing_terms_require_a_renewal_length()
    {
        var ex = Assert.Throws<DomainException>(() => RenewalTerms.Create(autoRenew: true, renewalLengthMonths: null, noticePeriodDays: 30));

        Assert.Equal(ContractErrors.RenewalLengthRequired, ex.Code);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(121)]
    public void Renewal_length_must_be_between_1_and_120_months(int months)
    {
        var ex = Assert.Throws<DomainException>(() => RenewalTerms.AutoRenewing(months, 30));

        Assert.Equal(ContractErrors.InvalidRenewalLength, ex.Code);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3651)]
    public void Notice_period_must_be_between_0_and_3650_days(int days)
    {
        var ex = Assert.Throws<DomainException>(() => RenewalTerms.FixedTerm(days));

        Assert.Equal(ContractErrors.InvalidNoticePeriod, ex.Code);
    }

    [Fact]
    public void Value_objects_compare_by_value()
    {
        Assert.Equal(RenewalTerms.AutoRenewing(12, 30), RenewalTerms.AutoRenewing(12, 30));
        Assert.Equal(Money.Of(10m, "eur"), Money.Of(10m, "EUR"));
        Assert.Equal(ContractOwner.Create("A", "A@Example.com"), ContractOwner.Create(" A ", "a@example.com"));
    }

    [Fact]
    public void Money_rejects_negative_amounts_and_bad_currency_codes()
    {
        Assert.Equal(ContractErrors.InvalidValue, Assert.Throws<DomainException>(() => Money.Of(-0.01m, "EUR")).Code);
        Assert.Equal(ContractErrors.InvalidCurrency, Assert.Throws<DomainException>(() => Money.Of(1m, "EURO")).Code);
        Assert.Equal(ContractErrors.InvalidCurrency, Assert.Throws<DomainException>(() => Money.Of(1m, "E1R")).Code);
    }

    [Theory]
    [InlineData("", "a@example.com")]
    [InlineData("Name", "not-an-email")]
    [InlineData("Name", "@example.com")]
    [InlineData("Name", "a@")]
    [InlineData("Name", "a b@example.com")]
    public void Owner_requires_a_name_and_a_plausible_email(string name, string email)
    {
        var ex = Assert.Throws<DomainException>(() => ContractOwner.Create(name, email));

        Assert.Equal(ContractErrors.InvalidOwner, ex.Code);
    }
}
