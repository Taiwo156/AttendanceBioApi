using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class LeaveTypeRepository : ILeaveTypeRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;
    private readonly QueryFilterBuilder _queryFilterBuilder;

    public LeaveTypeRepository(
        ISqlConnectionFactory sqlConnectionFactory,
        QueryFilterBuilder queryFilterBuilder)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
        _queryFilterBuilder = queryFilterBuilder;
    }

    public async Task<QueryFilterResult<LeaveType>> GetAllAsync(
        string companyId, string divisionId, string departmentId,
        ListFilterRequest request, CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        var parameters = new DynamicParameters();
        parameters.Add("CompanyId", companyId);
        parameters.Add("DivisionId", divisionId);
        parameters.Add("DepartmentId", departmentId);

        var config = _queryFilterBuilder.Configure(c => c
            .Alias("lt")
            .Search("LeaveTypeID", "Description")
            .Filter("Payable", "ActiveYN", "CarryOver")
            .Sort("Description", "MaximumDays", "LeaveTypeID")
        );

        var where = _queryFilterBuilder.BuildWhereClause(request, config, parameters);
        var orderBy = _queryFilterBuilder.BuildOrderBy(request, config);
        if (string.IsNullOrWhiteSpace(orderBy))
            orderBy = " ORDER BY lt.Description ASC";
        var pagination = _queryFilterBuilder.BuildPagination(request, parameters);

        var sql = $"""
            SELECT
                lt.CompanyID AS CompanyId,
                lt.DivisionID AS DivisionId,
                lt.DepartmentID AS DepartmentId,
                lt.LeaveTypeID AS LeaveTypeId,
                lt.Description,
                lt.Payable,
                lt.OnPayroll,
                lt.CalcOnLeaveDays,
                lt.MaximumDays,
                lt.MaxWorkingdays,
                lt.UsagePeriod,
                lt.BranchCode,
                lt.LeaveGender,
                lt.PayTypeID,
                lt.CarryOver,
                lt.ActiveYN,
                lt.ExcludeWeekends
            FROM dbo.PayrollHRPayrollLeaveType lt
            WHERE lt.CompanyID = @CompanyId
              AND lt.DivisionID = @DivisionId
              AND lt.DepartmentID = @DepartmentId
            {where}
            {orderBy}
            {pagination};
            """;

        var items = (await connection.QueryAsync<LeaveType>(
            new CommandDefinition(sql, parameters, cancellationToken: ct))).ToList();

        var countSql = $"""
            SELECT COUNT(*)
            FROM dbo.PayrollHRPayrollLeaveType lt
            WHERE lt.CompanyID = @CompanyId
              AND lt.DivisionID = @DivisionId
              AND lt.DepartmentID = @DepartmentId
            {where};
            """;

        var total = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: ct));

        return new QueryFilterResult<LeaveType>
        {
            Items = items,
            Total = total,
            Page = request.Page,
            Limit = request.Limit
        };
    }

    public async Task<LeaveType?> GetByIdAsync(
        string companyId, string divisionId, string departmentId, string leaveTypeId)
    {
        const string sql = @"
            SELECT
                CompanyID AS CompanyId,
                DivisionID AS DivisionId,
                DepartmentID AS DepartmentId,
                LeaveTypeID AS LeaveTypeId,
                Description,
                Payable,
                OnPayroll,
                CalcOnLeaveDays,
                MaximumDays,
                MaxWorkingdays,
                UsagePeriod,
                BranchCode,
                LeaveGender,
                PayTypeID,
                CarryOver,
                ActiveYN,
                ExcludeWeekends
            FROM dbo.PayrollHRPayrollLeaveType
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND LeaveTypeID = @LeaveTypeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<LeaveType>(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            LeaveTypeId = leaveTypeId
        });
    }

    public async Task<bool> ExistsAsync(
        string companyId, string divisionId, string departmentId, string leaveTypeId)
    {
        const string sql = @"
            SELECT COUNT(1)
            FROM dbo.PayrollHRPayrollLeaveType
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND LeaveTypeID = @LeaveTypeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        var count = await connection.ExecuteScalarAsync<int>(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            LeaveTypeId = leaveTypeId
        });

        return count > 0;
    }

    public async Task<bool> CreateAsync(LeaveType lt)
    {
        const string sql = @"
            INSERT INTO dbo.PayrollHRPayrollLeaveType
                (CompanyID, DivisionID, DepartmentID, LeaveTypeID,
                 Description, Payable, OnPayroll, CalcOnLeaveDays,
                 MaximumDays, MaxWorkingdays, UsagePeriod,
                 BranchCode, LeaveGender, PayTypeID,
                 CarryOver, ActiveYN, ExcludeWeekends)
            VALUES
                (@CompanyId, @DivisionId, @DepartmentId, @LeaveTypeId,
                 @Description, @Payable, @OnPayroll, @CalcOnLeaveDays,
                 @MaximumDays, @MaxWorkingdays, @UsagePeriod,
                 @BranchCode, @LeaveGender, @PayTypeID,
                 @CarryOver, @ActiveYN, @ExcludeWeekends)";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        try
        {
            await connection.ExecuteAsync(sql, lt);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public async Task UpdateAsync(LeaveType lt)
    {
        const string sql = @"
            UPDATE dbo.PayrollHRPayrollLeaveType
            SET Description = @Description,
                Payable = @Payable,
                OnPayroll = @OnPayroll,
                CalcOnLeaveDays = @CalcOnLeaveDays,
                MaximumDays = @MaximumDays,
                MaxWorkingdays = @MaxWorkingdays,
                UsagePeriod = @UsagePeriod,
                BranchCode = @BranchCode,
                LeaveGender = @LeaveGender,
                PayTypeID = @PayTypeID,
                CarryOver = @CarryOver,
                ActiveYN = @ActiveYN,
                ExcludeWeekends = @ExcludeWeekends
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND LeaveTypeID = @LeaveTypeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        await connection.ExecuteAsync(sql, lt);
    }

    public async Task DeleteAsync(
        string companyId, string divisionId, string departmentId, string leaveTypeId)
    {
        const string sql = @"
            DELETE FROM dbo.PayrollHRPayrollLeaveType
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND LeaveTypeID = @LeaveTypeId";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        await connection.ExecuteAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            LeaveTypeId = leaveTypeId
        });
    }
}