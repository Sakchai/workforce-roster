using WorkforceRoster.Api.Domain.Enums;

namespace WorkforceRoster.Api.Domain.Services;

public static class ExperienceCalculator
{
    public static int CalculateYears(DateOnly hireDate, DateOnly? asOf = null)
    {
        var today = asOf ?? DateOnly.FromDateTime(DateTime.UtcNow);
        if (hireDate > today) return 0;

        var years = today.Year - hireDate.Year;
        if (hireDate.AddYears(years) > today)
            years--;

        return Math.Max(0, years);
    }

    public static ExperienceTier CalculateTier(int yearsOfExperience)
    {
        return yearsOfExperience switch
        {
            >= 10 => ExperienceTier.TenPlusYears,
            >= 5 => ExperienceTier.FiveToTenYears,
            >= 3 => ExperienceTier.ThreeToFourYears,
            _ => ExperienceTier.ZeroToTwoYears
        };
    }

    public static (int Years, ExperienceTier Tier) Evaluate(DateOnly hireDate, DateOnly? asOf = null)
    {
        var years = CalculateYears(hireDate, asOf);
        return (years, CalculateTier(years));
    }
}
