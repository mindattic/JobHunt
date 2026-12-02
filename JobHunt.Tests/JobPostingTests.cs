using JobHunt.Core.Jobs;

namespace JobHunt.Tests;

[TestFixture]
public class JobPostingTests
{
    [TestCase(PayPeriod.Hour, 2080)]
    [TestCase(PayPeriod.Day, 260)]
    [TestCase(PayPeriod.Week, 52)]
    [TestCase(PayPeriod.Month, 12)]
    [TestCase(PayPeriod.Year, 1)]
    public void AnnualizedSalary_MultipliesByThePeriodsYearlyFactor(PayPeriod period, decimal factor)
    {
        var job = new JobPosting { SalaryMin = 50, SalaryMax = 60, SalaryPeriod = period };
        var (min, max) = job.AnnualizedSalary();
        Assert.That(min, Is.EqualTo(50 * factor));
        Assert.That(max, Is.EqualTo(60 * factor));
    }

    [Test]
    public void AnnualizedSalary_UnsetPeriod_IsTreatedAsAlreadyYearly()
    {
        var job = new JobPosting { SalaryMin = 90_000, SalaryMax = 110_000, SalaryPeriod = null };
        var (min, max) = job.AnnualizedSalary();
        Assert.That(min, Is.EqualTo(90_000));
        Assert.That(max, Is.EqualTo(110_000));
    }

    [Test]
    public void AnnualizedSalary_NullMinAndMax_StayNull()
    {
        var job = new JobPosting { SalaryMin = null, SalaryMax = null, SalaryPeriod = PayPeriod.Hour };
        var (min, max) = job.AnnualizedSalary();
        Assert.That(min, Is.Null);
        Assert.That(max, Is.Null);
    }

    [Test]
    public void AnnualizedSalary_OneSidedRange_LeavesTheOtherSideNull()
    {
        var minOnly = new JobPosting { SalaryMin = 50, SalaryMax = null, SalaryPeriod = PayPeriod.Hour };
        Assert.That(minOnly.AnnualizedSalary(), Is.EqualTo((104_000m, (decimal?)null)));

        var maxOnly = new JobPosting { SalaryMin = null, SalaryMax = 60, SalaryPeriod = PayPeriod.Hour };
        Assert.That(maxOnly.AnnualizedSalary(), Is.EqualTo(((decimal?)null, 124_800m)));
    }
}
