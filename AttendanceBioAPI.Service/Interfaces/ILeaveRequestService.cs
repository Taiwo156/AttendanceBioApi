using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Service.Interfaces;

public interface ILeaveRequestService
{
    Task<QueryFilterResult<LeaveRequest>> GetAllAsync(
        ListFilterRequest request, CancellationToken ct = default);

    Task<LeaveRequest?> GetByIdAsync(string requestId);

    Task<(bool Success, string Message, string? RequestId)> CreateAsync(CreateLeaveRequest request);

    Task<(bool Success, string Message)> UpdateAsync(string requestId, UpdateLeaveRequest request);

    Task<(bool Success, string Message)> ApproveAsync(string requestId);

    Task<(bool Success, string Message)> RejectAsync(string requestId, DecideLeaveRequest request);

    Task<(bool Success, string Message)> CancelAsync(string requestId);

    Task<(bool Success, string Message)> DeleteAsync(string requestId);

    /// <summary>Pending requests the current user can approve or reject now.</summary>
    Task<IReadOnlyList<AttendanceBioAPI.Data.Models.LeaveRequest>> GetAwaitingMeAsync();

    /// <summary>Null when the request does not exist or the user may not see it.</summary>
    Task<IReadOnlyList<AttendanceBioAPI.Data.Models.ProgressStep>?> GetProgressAsync(string requestId);
}