using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Data.Interfaces;

public interface ILeaveRequestRepository
{
    Task<QueryFilterResult<LeaveRequest>> GetAllAsync(
        string companyId, string divisionId, string departmentId,
        ListFilterRequest request, string? onlyEmployeeId = null, CancellationToken ct = default);

    Task<IReadOnlyList<LeaveRequest>> GetPendingAsync(string companyId, string divisionId, string departmentId);

    Task<LeaveRequest?> GetByIdAsync(
        string companyId, string divisionId, string departmentId, string requestId);

    Task<bool> CreateAsync(LeaveRequest request);

    Task UpdateAsync(LeaveRequest request);

    Task<bool> ApproveAsync(
        string companyId, string divisionId, string departmentId,
        string requestId, string decidedBy);

    Task<bool> RejectAsync(
        string companyId, string divisionId, string departmentId,
        string requestId, string decidedBy, string? reason);

    Task<bool> CancelAsync(
        string companyId, string divisionId, string departmentId,
        string requestId);

    Task<bool> DeleteAsync(
        string companyId, string divisionId, string departmentId,
        string requestId);

    Task<bool> OverlapsExistingAsync(
        string companyId, string divisionId, string departmentId,
        string employeeId, DateTime dateFrom, DateTime dateTo,
        string? excludeRequestId);
}