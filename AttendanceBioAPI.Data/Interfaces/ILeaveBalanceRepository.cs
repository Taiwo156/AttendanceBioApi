using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Data.Interfaces;

public interface ILeaveBalanceRepository
{
    Task<QueryFilterResult<LeaveBalance>> GetReportAsync(
        string companyId, string divisionId, string departmentId,
        ListFilterRequest request, int year, CancellationToken ct = default);

    Task<IReadOnlyList<LeaveBalance>> GetForEmployeeAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, int year, CancellationToken ct = default);

    Task<LeaveBalance?> GetOneAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year,
        CancellationToken ct = default);

    Task EnsureBalanceAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year);

    Task AddPendingAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days);

    Task SubtractPendingAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days);

    Task ApprovePendingAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days);

    Task ResetUsedAsync(
        System.Data.IDbConnection connection,
        System.Data.IDbTransaction transaction,
        string companyId, string divisionId, string departmentId,
        string employeeId, string leaveTypeId, int year, int days);
}