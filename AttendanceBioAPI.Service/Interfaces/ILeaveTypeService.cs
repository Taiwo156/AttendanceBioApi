using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Service.Interfaces;

public interface ILeaveTypeService
{
    Task<QueryFilterResult<LeaveType>> GetAllAsync(
        ListFilterRequest request, CancellationToken ct = default);

    Task<LeaveType?> GetByIdAsync(string leaveTypeId);

    Task<(bool Success, string Message)> CreateAsync(CreateLeaveTypeRequest request);
    Task<(bool Success, string Message)> UpdateAsync(string leaveTypeId, UpdateLeaveTypeRequest request);
    Task<(bool Success, string Message)> DeleteAsync(string leaveTypeId);
}