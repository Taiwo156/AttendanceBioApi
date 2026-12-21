using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class LeaveBalanceRepository : ILeaveBalanceRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;
    private readonly QueryFilterBuilder _queryFilterBuilder;

    public LeaveBalanceRepository(
        ISqlConnectionFactory sqlConnectionFactory,
        QueryFilterBuilder queryFilterBuilder)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
        _queryFilterBuilder = queryFilterBuilder;
    }

    private const string SelectClause = @"
        SELECT
            b.CompanyID AS CompanyId,
            b.DivisionID AS DivisionId,
            b.DepartmentID AS DepartmentId,
            b.EmployeeID AS EmployeeId,
            e.EmployeeName AS EmployeeName,
            b.LeaveTypeID AS LeaveTypeId,
            lt.Description AS LeaveTypeDescription,
            b.Year,
            b.EntitledDays,
            b.CarriedOverDays,
            b.UsedDays,
            b.PendingDays,
            b.RemainingDays AS RemainingDays
        FROM dbo.PayrollHRPayrollLeaveBalance b
        LEFT JOIN dbo.PayrollEmployees e
            ON e.CompanyID = b.CompanyID
           AND e.DivisionID = b.DivisionID
           AND e.DepartmentID = b.DepartmentID
           AND e.EmployeeID = b.EmployeeID
        LEFT JOIN dbo.PayrollHRPayrollLeaveType lt
            ON lt.CompanyID = b.CompanyID
           AND lt.DivisionID = b.DivisionID
           AND lt.DepartmentID = b.DepartmentID
           AND lt.LeaveTypeID = b.LeaveTypeID";

    public async Task<QueryFilterResult<LeaveBalance>> GetReportAsync(
        string companyId, string divisionId, string departmentId,
        ListFilterRequest request, int year, CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        var parameters = new DynamicParameters();
        parameters.Add("CompanyId", companyId);
        parameters.Add("DivisionId", divisionId);
        parameters.Add("DepartmentId", departmentId);
        parameters.Add("Year", year);

        var config = _queryFilterBuilder.Configure(c => c
            .Alias("b")
            .Search("EmployeeID", "EmployeeName")
            .Filter("LeaveTypeID", "EmployeeID", "EntitledDays", "CarriedOverDays", "UsedDays", "PendingDays", "RemainingDays")
            .Sort("EmployeeName", "LeaveTypeID")
        );

        var where = _queryFilterBuilder.BuildWhereClause(request, config, parameters);
        var orderBy = _queryFilterBuilder.BuildOrderBy(request, config);
        if (string.IsNullOrWhiteSpace(orderBy))
            orderBy = " ORDER BY e.EmployeeName ASC, lt.Description ASC";
        var pagination = _queryFilterBuilder.BuildPagination(request, parameters);

        var sql = $"""
            {SelectClause}
            WHERE b.CompanyID = @CompanyId
              AND b.DivisionID = @DivisionId
              AND b.DepartmentID = @DepartmentId
              AND b.Year = @Year
            {where}
            {orderBy}
            {pagination};
            """;

        var items = (await connection.QueryAsync<LeaveBalance>(
            new CommandDefinition(sql, parameters, cancellationToken: ct))).ToList();

        var countSql = $"""
            SELECT COUNT(*)
            FROM dbo.PayrollHRPayrollLeaveBalance b
            LEFT JOIN dbo.PayrollEmployees e
                ON e.CompanyID = b.CompanyID
               AND e.DivisionID = b.DivisionID
               AND e.DepartmentID = b.DepartmentID
               AND e.EmployeeID = b.EmployeeID
            WHERE b.CompanyID = @CompanyId
              AND b.DivisionID = @DivisionId
              AND b.DepartmentID = @DepartmentId
              AND b.Year = @Year
            {where};
            """;

        var total = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: ct));

        return new QueryFilterResult<LeaveBalance>
        {
            Items = items,
            Total = total,
            Page = request.Page,
            Limit = request.Limit
        };
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetForEmployeeAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, int year, CancellationToken ct = default)
    {
        var sql = $"""
            {SelectClause}
            WHERE b.CompanyID = @CompanyId
              AND b.DivisionID = @DivisionId
              AND b.DepartmentID = @DepartmentId
              AND b.EmployeeID = @EmployeeId
              AND b.Year = @Year
            ORDER BY lt.Description ASC;
            """;

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        var rows = await connection.QueryAsync<LeaveBalance>(
            new CommandDefinition(sql, new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                EmployeeId = employeeId,
                Year = year
            }, cancellationToken: ct));

        return rows.ToList();
    }

    public async Task<LeaveBalance?> GetOneAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, CancellationToken ct = default)
    {
        var sql = $"""
            {SelectClause}
            WHERE b.CompanyID = @CompanyId
              AND b.DivisionID = @DivisionId
              AND b.DepartmentID = @DepartmentId
              AND b.EmployeeID = @EmployeeId
              AND b.LeaveTypeID = @LeaveTypeId
              AND b.Year = @Year;
            """;

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        return await connection.QuerySingleOrDefaultAsync<LeaveBalance>(
            new CommandDefinition(sql, new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                EmployeeId = employeeId,
                LeaveTypeId = leaveTypeId,
                Year = year
            }, cancellationToken: ct));
    }

    public async Task EnsureBalanceAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year)
    {
        const string sql = @"
            IF NOT EXISTS (
                SELECT 1 FROM dbo.PayrollHRPayrollLeaveBalance
                WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
                  AND DepartmentID = @DepartmentId AND EmployeeID = @EmployeeId
                  AND LeaveTypeID = @LeaveTypeId AND Year = @Year
            )
            BEGIN
                DECLARE @MaxDays INT = 0;
                SELECT @MaxDays = ISNULL(MaximumDays, 0)
                FROM dbo.PayrollHRPayrollLeaveType
                WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
                  AND DepartmentID = @DepartmentId AND LeaveTypeID = @LeaveTypeId;

                INSERT INTO dbo.PayrollHRPayrollLeaveBalance
                    (CompanyID, DivisionID, DepartmentID, EmployeeID, LeaveTypeID,
                     Year, EntitledDays, CarriedOverDays, UsedDays, PendingDays)
                VALUES
                    (@CompanyId, @DivisionId, @DepartmentId, @EmployeeId, @LeaveTypeId,
                     @Year, @MaxDays, 0, 0, 0);
            END";

        await connection.ExecuteAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            Year = year,
        }, transaction);
    }

    public async Task AddPendingAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days)
    {
        const string sql = @"
            UPDATE dbo.PayrollHRPayrollLeaveBalance
            SET PendingDays = PendingDays + @Days
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId
              AND LeaveTypeID = @LeaveTypeId
              AND Year = @Year";

        await connection.ExecuteAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            Year = year,
            Days = days
        }, transaction);
    }

    public async Task SubtractPendingAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days)
    {
        const string sql = @"
            UPDATE dbo.PayrollHRPayrollLeaveBalance
            SET PendingDays = CASE
                WHEN PendingDays - @Days < 0 THEN 0
                ELSE PendingDays - @Days
            END
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId
              AND LeaveTypeID = @LeaveTypeId
              AND Year = @Year";

        await connection.ExecuteAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            Year = year,
            Days = days
        }, transaction);
    }

    public async Task ApprovePendingAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days)
    {
        const string sql = @"
            UPDATE dbo.PayrollHRPayrollLeaveBalance
            SET PendingDays = CASE
                    WHEN PendingDays - @Days < 0 THEN 0
                    ELSE PendingDays - @Days
                END,
                UsedDays = UsedDays + @Days
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId
              AND LeaveTypeID = @LeaveTypeId
              AND Year = @Year";

        await connection.ExecuteAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            Year = year,
            Days = days
        }, transaction);
    }

    public async Task ResetUsedAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days)
    {
        const string sql = @"
            UPDATE dbo.PayrollHRPayrollLeaveBalance
            SET UsedDays = CASE
                WHEN UsedDays - @Days < 0 THEN 0
                ELSE UsedDays - @Days
            END
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId
              AND LeaveTypeID = @LeaveTypeId
              AND Year = @Year";

        await connection.ExecuteAsync(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            EmployeeId = employeeId,
            LeaveTypeId = leaveTypeId,
            Year = year,
            Days = days
        }, transaction);
    }
}