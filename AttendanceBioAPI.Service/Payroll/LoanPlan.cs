using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Service.Payroll;

/// <summary>
/// Flat interest (principal × yearly rate × years) repaid in equal monthly instalments.
/// The last instalment takes the rounding, so the schedule always adds up exactly.
/// </summary>
public static class LoanPlan
{
    public sealed record Plan(decimal Interest, decimal Total, decimal Installment, IReadOnlyList<LoanInstallment> Schedule);

    public static Plan Build(decimal principal, decimal annualRate, int months, DateTime startMonth)
    {
        var interest = Math.Round(principal * annualRate / 100m * months / 12m, 2, MidpointRounding.AwayFromZero);
        var total = principal + interest;
        var installment = Math.Floor(total * 100m / months) / 100m;
        var principalPart = Math.Floor(principal * 100m / months) / 100m;

        var schedule = Enumerable.Range(1, months).Select(n =>
        {
            var last = n == months;
            var amount = last ? total - installment * (months - 1) : installment;
            var part = last ? principal - principalPart * (months - 1) : principalPart;

            return new LoanInstallment
            {
                InstallmentNo = n,
                DueMonth = startMonth.AddMonths(n - 1),
                Principal = part,
                Interest = amount - part,
                Amount = amount
            };
        }).ToList();

        return new Plan(interest, total, installment, schedule);
    }
}
