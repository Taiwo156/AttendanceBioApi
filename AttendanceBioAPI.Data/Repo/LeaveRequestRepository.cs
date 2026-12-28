using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class LeaveRequestRepository : ILeaveRequestRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;
    private readonly QueryFilterBuilder _queryFilterBuilder;
    private readonly ILeaveBalanceRepository _balanceRepository;

    public LeaveRequestRepository(
        ISqlConnectionFactory sqlConnectionFactory,
        QueryFilterBuilder queryFilterBuilder,
        ILeaveBalanceRepository balanceRepository)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
        _queryFilterBuilder = queryFilterBuilder;
        _balanceRepository = balanceRepository;
    }

    private const string SelectClause = @"
        SELECT
            h.CompanyID AS CompanyId,
            h.DivisionID AS DivisionId,
            h.DepartmentID AS DepartmentId,
            h.LeaveID AS RequestId,
            d.EmployeeID AS EmployeeId,
            d.EmployeeName,
            d.LeaveType,
            lt.Description AS LeaveTypeDescription,
            d.DateFrom,
            d.DateTo,
            d.LeaveDays AS DaysRequested,
            d.Notes AS Reason,
            d.Status,
            d.BranchCode,
            d.EnteredDate AS RequestedAt,
            d.EnteredBy AS RequestedBy,
            d.Approved,
            d.ApprovedBy AS DecidedBy,
            d.ApprovedDate AS DecidedAt,
            d.NotesB AS DecisionReason
        FROM dbo.PayrollHRPayrollLeaveDetail d
        INNER JOIN dbo.PayrollHRPayrollLeaveHeader h
            ON h.CompanyID = d.CompanyID
           AND h.DivisionID = d.DivisionID
           AND h.DepartmentID = d.DepartmentID
           AND h.LeaveID = d.HeaderLeaveID
        LEFT JOIN dbo.PayrollHRPayrollLeaveType lt
            ON lt.CompanyID = d.CompanyID
           AND lt.DivisionID = d.DivisionID
           AND lt.DepartmentID = d.DepartmentID
           AND lt.LeaveTypeID = d.LeaveType";

    public async Task<QueryFilterResult<LeaveRequest>> GetAllAsync(
        string companyId, string divisionId, string departmentId,
        ListFilterRequest request, string? onlyEmployeeId = null, CancellationToken ct = default)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync(ct);

        var parameters = new DynamicParameters();
        parameters.Add("CompanyId", companyId);
        parameters.Add("DivisionId", divisionId);
        parameters.Add("DepartmentId", departmentId);

        var config = _queryFilterBuilder.Configure(c => c
            .Alias("d")
            .Search("EmployeeID", "EmployeeName")
            .Filter("LeaveType", "Status", "BranchCode", "EmployeeID", "DateFrom", "DateTo", "LeaveDays")
            .Sort("EnteredDate", "DateFrom", "EmployeeName")
        );

        var where = _queryFilterBuilder.BuildWhereClause(request, config, parameters);
        if (onlyEmployeeId is not null)
        {
            // Kept separate from caller-supplied filters so it cannot be overridden.
            parameters.Add("OwnEmployeeId", onlyEmployeeId);
        }
        var ownClause = onlyEmployeeId is null ? "" : " AND d.EmployeeID = @OwnEmployeeId";
        var orderBy = _queryFilterBuilder.BuildOrderBy(request, config);
        if (string.IsNullOrWhiteSpace(orderBy))
            orderBy = " ORDER BY d.EnteredDate DESC";
        var pagination = _queryFilterBuilder.BuildPagination(request, parameters);

        var sql = $"""
            {SelectClause}
            WHERE d.CompanyID = @CompanyId
              AND d.DivisionID = @DivisionId
              AND d.DepartmentID = @DepartmentId
              {ownClause}
            {where}
            {orderBy}
            {pagination};
            """;

        var items = (await connection.QueryAsync<LeaveRequest>(
            new CommandDefinition(sql, parameters, cancellationToken: ct))).ToList();

        var countSql = $"""
            SELECT COUNT(*)
            FROM dbo.PayrollHRPayrollLeaveDetail d
            INNER JOIN dbo.PayrollHRPayrollLeaveHeader h
                ON h.CompanyID = d.CompanyID
               AND h.DivisionID = d.DivisionID
               AND h.DepartmentID = d.DepartmentID
               AND h.LeaveID = d.HeaderLeaveID
            WHERE d.CompanyID = @CompanyId
              AND d.DivisionID = @DivisionId
              AND d.DepartmentID = @DepartmentId
              {ownClause}
            {where};
            """;

        var total = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(countSql, parameters, cancellationToken: ct));

        return new QueryFilterResult<LeaveRequest>
        {
            Items = items,
            Total = total,
            Page = request.Page,
            Limit = request.Limit
        };
    }

    public async Task<IReadOnlyList<LeaveRequest>> GetPendingAsync(
        string companyId, string divisionId, string departmentId)
    {
        using var connection = _sqlConnectionFactory.Create();

        return (await connection.QueryAsync<LeaveRequest>($"""
            {SelectClause}
            WHERE d.CompanyID = @CompanyId
              AND d.DivisionID = @DivisionId
              AND d.DepartmentID = @DepartmentId
              AND d.Status = 'Pending'
            ORDER BY d.EnteredDate
            """, new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId })).ToList();
    }

    public async Task<LeaveRequest?> GetByIdAsync(
        string companyId, string divisionId, string departmentId, string requestId)
    {
        var sql = $"""
            {SelectClause}
            WHERE d.CompanyID = @CompanyId
              AND d.DivisionID = @DivisionId
              AND d.DepartmentID = @DepartmentId
              AND h.LeaveID = @RequestId;
            """;

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        return await connection.QuerySingleOrDefaultAsync<LeaveRequest>(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            RequestId = requestId
        });
    }

    public async Task<bool> CreateAsync(LeaveRequest request)
    {
        const string headerSql = @"
            INSERT INTO dbo.PayrollHRPayrollLeaveHeader
                (CompanyID, DivisionID, DepartmentID, LeaveID, LeaveType,
                 Total, EnteredBy, Approved, BranchCode)
            VALUES
                (@CompanyId, @DivisionId, @DepartmentId, @RequestId, @LeaveType,
                 @Total, @EnteredBy, 0, @BranchCode);";

        const string detailSql = @"
            INSERT INTO dbo.PayrollHRPayrollLeaveDetail
                (CompanyID, DivisionID, DepartmentID, LeaveType, EmployeeID,
                 DateFrom, DateTo, LeaveDays, EmployeeName, Notes,
                 Status, BranchCode, EnteredBy, EnteredDate, Approved, HeaderLeaveID)
            VALUES
                (@CompanyId, @DivisionId, @DepartmentId, @LeaveType, @EmployeeId,
                 @DateFrom, @DateTo, @DaysRequested, @EmployeeName, @Reason,
                 @Status, @BranchCode, @EnteredBy, @EnteredDate, 0, @RequestId);";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            await connection.ExecuteAsync(headerSql, new
            {
                request.CompanyId,
                request.DivisionId,
                request.DepartmentId,
                request.RequestId,
                request.LeaveType,
                Total = request.DaysRequested ?? 0,
                EnteredBy = request.RequestedBy,
                request.BranchCode
            }, transaction);

            await connection.ExecuteAsync(detailSql, new
            {
                request.CompanyId,
                request.DivisionId,
                request.DepartmentId,
                request.LeaveType,
                request.EmployeeId,
                request.DateFrom,
                request.DateTo,
                request.DaysRequested,
                request.EmployeeName,
                request.Reason,
                request.Status,
                request.BranchCode,
                EnteredBy = request.RequestedBy,
                EnteredDate = request.RequestedAt,
                request.RequestId
            }, transaction);

            // Ensure a balance row exists (lazy create with leave-type default entitlement)
            const int defaultEntitlement = 0; // will be overridden by EnsureBalance logic

            await _balanceRepository.EnsureBalanceAsync(
                connection, transaction,
                request.CompanyId, request.DivisionId, request.DepartmentId,
                request.EmployeeId, request.LeaveType, request.DateFrom.Year);

            await _balanceRepository.AddPendingAsync(
                connection, transaction,
                request.CompanyId, request.DivisionId, request.DepartmentId,
                request.EmployeeId, request.LeaveType, request.DateFrom.Year,
                request.DaysRequested ?? 0);

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task UpdateAsync(LeaveRequest request)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            var p = new
            {
                request.CompanyId,
                request.DivisionId,
                request.DepartmentId,
                request.RequestId,
                request.LeaveType,
                request.DateFrom,
                request.DateTo,
                request.DaysRequested,
                request.Reason,
                request.BranchCode,
                Total = request.DaysRequested ?? 0
            };

            // 1. Read the OLD values before updating
            var old = await connection.QuerySingleOrDefaultAsync<(string LeaveType, string EmployeeId, DateTime DateFrom, int? LeaveDays)>(@"
            SELECT LeaveType, EmployeeID AS EmployeeId, DateFrom, LeaveDays
            FROM dbo.PayrollHRPayrollLeaveDetail
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND HeaderLeaveID = @RequestId;",
                p, transaction);

            // 2. Subtract the OLD pending days (only if same leave type/year)
            var sameType = old.LeaveType == request.LeaveType
                           && old.DateFrom.Year == request.DateFrom.Year;

            if (sameType && (old.LeaveDays ?? 0) > 0)
            {
                await _balanceRepository.SubtractPendingAsync(
                    connection, transaction,
                    request.CompanyId, request.DivisionId, request.DepartmentId,
                    old.EmployeeId, old.LeaveType, old.DateFrom.Year,
                    old.LeaveDays ?? 0);
            }
            else
            {
                // Leave type or year changed — clear the old, seed the new
                if ((old.LeaveDays ?? 0) > 0)
                {
                    await _balanceRepository.SubtractPendingAsync(
                        connection, transaction,
                        request.CompanyId, request.DivisionId, request.DepartmentId,
                        old.EmployeeId, old.LeaveType, old.DateFrom.Year,
                        old.LeaveDays ?? 0);
                }

                await _balanceRepository.EnsureBalanceAsync(
                    connection, transaction,
                    request.CompanyId, request.DivisionId, request.DepartmentId,
                    request.EmployeeId ?? old.EmployeeId, request.LeaveType,
                    request.DateFrom.Year);
            }

            // 3. Update header + detail
            await connection.ExecuteAsync(@"
            UPDATE dbo.PayrollHRPayrollLeaveHeader
            SET LeaveType = @LeaveType, Total = @Total, BranchCode = @BranchCode
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND LeaveID = @RequestId;",
                p, transaction);

            await connection.ExecuteAsync(@"
            UPDATE dbo.PayrollHRPayrollLeaveDetail
            SET LeaveType = @LeaveType,
                DateFrom = @DateFrom,
                DateTo = @DateTo,
                LeaveDays = @DaysRequested,
                Notes = @Reason,
                BranchCode = @BranchCode
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND HeaderLeaveID = @RequestId;",
                p, transaction);

            // 4. Add the NEW pending days
            await _balanceRepository.AddPendingAsync(
                connection, transaction,
                request.CompanyId, request.DivisionId, request.DepartmentId,
                old.EmployeeId, request.LeaveType, request.DateFrom.Year,
                request.DaysRequested ?? 0);

            await transaction.CommitAsync();
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> ApproveAsync(
        string companyId, string divisionId, string departmentId,
        string requestId, string decidedBy)
    {
        const string headerSql = @"
            UPDATE dbo.PayrollHRPayrollLeaveHeader
            SET Approved = 1,
                ApprovedBy = @DecidedBy,
                ApprovedDate = SYSUTCDATETIME()
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND LeaveID = @RequestId;";

        const string detailSql = @"
            UPDATE dbo.PayrollHRPayrollLeaveDetail
            SET Status = 'Approved',
                Approved = 1,
                ApprovedBy = @DecidedBy,
                ApprovedDate = SYSUTCDATETIME()
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND HeaderLeaveID = @RequestId
              AND Status = 'Pending';
            SELECT @@ROWCOUNT;";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            var p = new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                RequestId = requestId,
                DecidedBy = decidedBy
            };

            // The detail row is claimed first so two decisions cannot both move the balance.
            if (await connection.ExecuteScalarAsync<int>(detailSql, p, transaction) == 0)
            {
                await transaction.RollbackAsync();
                return false;
            }

            await connection.ExecuteAsync(headerSql, p, transaction);

            // Fetch the request details for the balance update
            var detail = await connection.QuerySingleAsync<(string LeaveType, string EmployeeId, DateTime DateFrom, int? LeaveDays)>(@"
                SELECT LeaveType, EmployeeID AS EmployeeId, DateFrom, LeaveDays
                FROM dbo.PayrollHRPayrollLeaveDetail
                WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
                  AND DepartmentID = @DepartmentId AND HeaderLeaveID = @RequestId;",
                p, transaction);

            await _balanceRepository.ApprovePendingAsync(
                connection, transaction,
                companyId, divisionId, departmentId,
                detail.EmployeeId, detail.LeaveType, detail.DateFrom.Year,
                detail.LeaveDays ?? 0);

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> RejectAsync(
        string companyId, string divisionId, string departmentId,
        string requestId, string decidedBy, string? reason)
    {
        const string headerSql = @"
            UPDATE dbo.PayrollHRPayrollLeaveHeader
            SET Approved = 0,
                ApprovedBy = @DecidedBy,
                ApprovedDate = SYSUTCDATETIME()
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND LeaveID = @RequestId;";

        const string detailSql = @"
            UPDATE dbo.PayrollHRPayrollLeaveDetail
            SET Status = 'Rejected',
                Approved = 0,
                ApprovedBy = @DecidedBy,
                ApprovedDate = SYSUTCDATETIME(),
                NotesB = @Reason
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND HeaderLeaveID = @RequestId
              AND Status = 'Pending';
            SELECT @@ROWCOUNT;";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            var p = new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                RequestId = requestId,
                DecidedBy = decidedBy,
                Reason = reason
            };

            // The detail row is claimed first so two decisions cannot both move the balance.
            if (await connection.ExecuteScalarAsync<int>(detailSql, p, transaction) == 0)
            {
                await transaction.RollbackAsync();
                return false;
            }

            await connection.ExecuteAsync(headerSql, p, transaction);

            var detail = await connection.QuerySingleAsync<(string LeaveType, string EmployeeId, DateTime DateFrom, int? LeaveDays)>(@"
                SELECT LeaveType, EmployeeID AS EmployeeId, DateFrom, LeaveDays
                FROM dbo.PayrollHRPayrollLeaveDetail
                WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
                  AND DepartmentID = @DepartmentId AND HeaderLeaveID = @RequestId;",
                p, transaction);

            await _balanceRepository.SubtractPendingAsync(
                connection, transaction,
                companyId, divisionId, departmentId,
                detail.EmployeeId, detail.LeaveType, detail.DateFrom.Year,
                detail.LeaveDays ?? 0);

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> CancelAsync(
    string companyId, string divisionId, string departmentId, string requestId)
    {
        const string detailSql = @"
        UPDATE dbo.PayrollHRPayrollLeaveDetail
        SET Status = 'Cancelled'
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND HeaderLeaveID = @RequestId
          AND Status = 'Pending';";

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            var p = new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                RequestId = requestId
            };

            var detail = await connection.QuerySingleOrDefaultAsync<(string LeaveType, string EmployeeId, DateTime DateFrom, int? LeaveDays, string Status)>(@"
            SELECT LeaveType, EmployeeID AS EmployeeId, DateFrom, LeaveDays, Status
            FROM dbo.PayrollHRPayrollLeaveDetail
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND HeaderLeaveID = @RequestId;",
                p, transaction);

            if (detail.Status != "Pending")
            {
                await transaction.RollbackAsync();
                return false;
            }

            await connection.ExecuteAsync(detailSql, p, transaction);

            if ((detail.LeaveDays ?? 0) > 0)
            {
                await _balanceRepository.SubtractPendingAsync(
                    connection, transaction,
                    companyId, divisionId, departmentId,
                    detail.EmployeeId, detail.LeaveType, detail.DateFrom.Year,
                    detail.LeaveDays ?? 0);
            }

            await transaction.CommitAsync();
            return true;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> DeleteAsync(
    string companyId, string divisionId, string departmentId, string requestId)
    {
        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        using var transaction = connection.BeginTransaction();

        try
        {
            var p = new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId,
                RequestId = requestId
            };

            var detail = await connection.QuerySingleOrDefaultAsync<(string LeaveType, string EmployeeId, DateTime DateFrom, int? LeaveDays, string Status)>(@"
            SELECT LeaveType, EmployeeID AS EmployeeId, DateFrom, LeaveDays, Status
            FROM dbo.PayrollHRPayrollLeaveDetail
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND HeaderLeaveID = @RequestId;",
                p, transaction);

            if (detail.Status == "Pending" && (detail.LeaveDays ?? 0) > 0)
            {
                await _balanceRepository.SubtractPendingAsync(
                    connection, transaction,
                    companyId, divisionId, departmentId,
                    detail.EmployeeId, detail.LeaveType, detail.DateFrom.Year,
                    detail.LeaveDays ?? 0);
            }

            await connection.ExecuteAsync(@"
            DELETE FROM dbo.PayrollHRPayrollLeaveDetail
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND HeaderLeaveID = @RequestId;",
                p, transaction);

            var h = await connection.ExecuteScalarAsync<int>(@"
            DELETE FROM dbo.PayrollHRPayrollLeaveHeader
            WHERE CompanyID = @CompanyId AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId AND LeaveID = @RequestId;
            SELECT @@ROWCOUNT;",
                p, transaction);

            await transaction.CommitAsync();
            return h > 0;
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }
    }

    public async Task<bool> OverlapsExistingAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, DateTime dateFrom, DateTime dateTo,
        string? excludeRequestId)
    {
        var sql = @"
            SELECT COUNT(1)
            FROM dbo.PayrollHRPayrollLeaveDetail
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND EmployeeID = @EmployeeId
              AND Status IN ('Pending', 'Approved')
              AND DateFrom <= @DateTo
              AND DateTo >= @DateFrom";

        if (!string.IsNullOrWhiteSpace(excludeRequestId))
        {
            sql += " AND (HeaderLeaveID IS NULL OR HeaderLeaveID <> @ExcludeRequestId)";
        }

        using var connection = _sqlConnectionFactory.Create();
        await connection.OpenAsync();

        var count = await connection.ExecuteScalarAsync<int>(sql, new
        {
            CompanyId = companyId,
            DivisionId = divisionId,
            DepartmentId = departmentId,
            EmployeeId = employeeId,
            DateFrom = dateFrom.Date,
            DateTo = dateTo.Date,
            ExcludeRequestId = excludeRequestId
        });

        return count > 0;
    }
}