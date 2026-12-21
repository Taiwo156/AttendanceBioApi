using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class CompanyStandardRepository : ICompanyStandardRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public CompanyStandardRepository(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    private const string SelectSql = @"
        SELECT TOP 1
            CompanyID AS CompanyId,
            DivisionID AS DivisionId,
            DepartmentID AS DepartmentId,
            CompanyStdID AS CompanyStdId,
            TaxFiscalYear,
            CurrentPeriod,
            Prorate,
            PorationBasis,
            GrossUpNonStatutoryforTax,
            ResumptionTime,
            GraceTime,
            WorkingHrs,
            WorkingDays,
            BioSaturday,
            BioSunday,
            NoofLatenessAsAbsent,
            LeaveDaysWithWeekends,
            AutoPromotion,
            EmployeeProbationPeriod
        FROM dbo.PayrollHRPayrollCompanyStandard
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
        ORDER BY CompanyStdID";

    public async Task<CompanyStandard?> GetAsync(
        string companyId, string divisionId, string departmentId,
        CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        return await connection.QuerySingleOrDefaultAsync<CompanyStandard>(
            new CommandDefinition(SelectSql, new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            }, cancellationToken: ct));
    }

    public async Task UpdateAsync(CompanyStandard s, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(s.CompanyStdId))
            s.CompanyStdId = Guid.NewGuid().ToString();

        const string checkSql = @"
        SELECT COUNT(1)
        FROM dbo.PayrollHRPayrollCompanyStandard
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND CompanyStdID = @CompanyStdId";

        const string insertSql = @"
        INSERT INTO dbo.PayrollHRPayrollCompanyStandard
            (CompanyID, DivisionID, DepartmentID, CompanyStdID,
             TaxFiscalYear, CurrentPeriod, Prorate, PorationBasis,
             GrossUpNonStatutoryforTax, ResumptionTime, GraceTime,
             WorkingHrs, WorkingDays, BioSaturday, BioSunday,
             NoofLatenessAsAbsent, LeaveDaysWithWeekends,
             AutoPromotion, EmployeeProbationPeriod)
        VALUES
            (@CompanyId, @DivisionId, @DepartmentId, @CompanyStdId,
             @TaxFiscalYear, @CurrentPeriod, @Prorate, @PorationBasis,
             @GrossUpNonStatutoryforTax, @ResumptionTime, @GraceTime,
             @WorkingHrs, @WorkingDays, @BioSaturday, @BioSunday,
             @NoofLatenessAsAbsent, @LeaveDaysWithWeekends,
             @AutoPromotion, @EmployeeProbationPeriod)";

        const string updateSql = @"
        UPDATE dbo.PayrollHRPayrollCompanyStandard
        SET TaxFiscalYear = @TaxFiscalYear,
            CurrentPeriod = @CurrentPeriod,
            Prorate = @Prorate,
            PorationBasis = @PorationBasis,
            GrossUpNonStatutoryforTax = @GrossUpNonStatutoryforTax,
            ResumptionTime = @ResumptionTime,
            GraceTime = @GraceTime,
            WorkingHrs = @WorkingHrs,
            WorkingDays = @WorkingDays,
            BioSaturday = @BioSaturday,
            BioSunday = @BioSunday,
            NoofLatenessAsAbsent = @NoofLatenessAsAbsent,
            LeaveDaysWithWeekends = @LeaveDaysWithWeekends,
            AutoPromotion = @AutoPromotion,
            EmployeeProbationPeriod = @EmployeeProbationPeriod
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND CompanyStdID = @CompanyStdId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        var exists = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(checkSql, s, cancellationToken: ct));

        var sql = exists > 0 ? updateSql : insertSql;
        await connection.ExecuteAsync(
            new CommandDefinition(sql, s, cancellationToken: ct));
    }
}