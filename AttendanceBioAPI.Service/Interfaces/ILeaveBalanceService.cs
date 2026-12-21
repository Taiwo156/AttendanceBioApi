using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Service.Interfaces;

public interface ILeaveBalanceService
{
    Task<QueryFilterResult<LeaveBalance>> GetReportAsync(
        ListFilterRequest request, int year, CancellationToken ct = default);

    Task<IReadOnlyList<LeaveBalance>> GetForEmployeeAsync(
        string employeeId, int year, CancellationToken ct = default);
}