using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Domain.Tests.Registry;

/// <summary>
/// The arithmetic of a premium that is not a full term: the version premium, the unearned premium and the
/// two changes a transaction records (docs/phase2-domain.md §9).
/// </summary>
/// <remarks>
/// The numbers are the worked example of the normative document, to the cent: an auto policy of 2026 at
/// 600.00 with two endorsements and a cancellation. A test that recomputes the example is what makes the
/// formulas a rule rather than a paragraph.
/// </remarks>
[TestClass]
public sealed class PremiumPeriodTests
{
    private static readonly DateOnly Effective = new(2026, 1, 1);

    private static readonly DateOnly Expiration = new(2027, 1, 1);

    private const int TermDays = 365;

    [TestMethod]
    public void VersionPremium_IsTheTotalReducedByTheDaysTheVersionPrices()
    {
        Assert.AreEqual(600.00m, PremiumPeriod.VersionPremium(600.00m, 365, TermDays));
        Assert.AreEqual(542.47m, PremiumPeriod.VersionPremium(720.00m, 275, TermDays));
        Assert.AreEqual(378.08m, PremiumPeriod.VersionPremium(750.00m, 184, TermDays));
    }

    [TestMethod]
    public void ThePeriodDaysOfAVersion_AreTheDaysFromItsEffectiveDateToTheEndOfTheTerm()
    {
        Assert.AreEqual(275, new PolicyTerm { EffectiveDate = Effective, ExpirationDate = Expiration }.DaysToExpiration(new DateOnly(2026, 4, 1)));
        Assert.AreEqual(184, new PolicyTerm { EffectiveDate = Effective, ExpirationDate = Expiration }.DaysToExpiration(new DateOnly(2026, 7, 1)));
        Assert.AreEqual(TermDays, new PolicyTerm { EffectiveDate = Effective, ExpirationDate = Expiration }.DaysToExpiration(Effective));
    }

    [TestMethod]
    public void UnearnedPremium_IsThePartOfTheVersionPremiumTheRemainingDaysCarry()
    {
        Assert.AreEqual(314.38m, PremiumPeriod.Unearned(378.08m, 184, Expiration, new DateOnly(2026, 8, 1)));
        Assert.AreEqual(0.00m, PremiumPeriod.Unearned(378.08m, 184, Expiration, Expiration));
        Assert.AreEqual(378.08m, PremiumPeriod.Unearned(378.08m, 184, Expiration, new DateOnly(2026, 7, 1)));
    }

    [TestMethod]
    public void AnEndorsementChargesTheNewVersionAndRefundsWhatTheOldOneHadNotEarned()
    {
        Assert.AreEqual(
            90.42m,
            PremiumPeriod.EndorsementChange(542.47m, 600.00m, TermDays, Expiration, new DateOnly(2026, 4, 1)));

        Assert.AreEqual(
            15.12m,
            PremiumPeriod.EndorsementChange(378.08m, 542.47m, 275, Expiration, new DateOnly(2026, 7, 1)));
    }

    [TestMethod]
    public void ACancellationRefundsTheUnearnedPremium_AsANegativeAmount()
    {
        Assert.AreEqual(
            -189.04m,
            PremiumPeriod.CancellationRefund(378.08m, 184, Expiration, new DateOnly(2026, 10, 1)));
    }

    [TestMethod]
    public void AFlatCancellationRefundsTheWholePremium()
    {
        Assert.AreEqual(-600.00m, PremiumPeriod.CancellationRefund(600.00m, TermDays, Expiration, Effective));
    }

    [TestMethod]
    public void TheJournalOfTheExampleAddsUp_AndEarnedPlusUnearnedIsTheWrittenPremium()
    {
        decimal first = PremiumPeriod.VersionPremium(600.00m, 365, TermDays);
        decimal second = PremiumPeriod.VersionPremium(720.00m, 275, TermDays);
        decimal third = PremiumPeriod.VersionPremium(750.00m, 184, TermDays);

        decimal endorsed = PremiumPeriod.EndorsementChange(second, first, TermDays, Expiration, new DateOnly(2026, 4, 1));
        decimal raised = PremiumPeriod.EndorsementChange(third, second, 275, Expiration, new DateOnly(2026, 7, 1));

        decimal written = first + endorsed + raised;
        decimal unearned = PremiumPeriod.Unearned(third, 184, Expiration, new DateOnly(2026, 8, 1));

        Assert.AreEqual(705.54m, written);
        Assert.AreEqual(391.16m, written - unearned);

        decimal refund = PremiumPeriod.CancellationRefund(third, 184, Expiration, new DateOnly(2026, 10, 1));
        Assert.AreEqual(516.50m, written + refund);
    }

    [TestMethod]
    public void ATermWithoutDays_IsRefused()
    {
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PremiumPeriod.VersionPremium(600.00m, 0, 0));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PremiumPeriod.VersionPremium(600.00m, 400, 365));
    }
}
