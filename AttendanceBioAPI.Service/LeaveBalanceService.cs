using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;

namespace AttendanceBioAPI.Service;

public class LeaveBalanceService : ILeaveBalanceService
{
    private readonly ILeaveBalanceRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public LeaveBalanceService(
        ILeaveBalanceRepository repository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<QueryFilterResult<LeaveBalance>> GetReportAsync(
        ListFilterRequest request, int year, CancellationToken ct = default)
    {
        return await _repository.GetReportAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request, year, ct);
    }

    public async Task<IReadOnlyList<LeaveBalance>> GetForEmployeeAsync(
        string employeeId, int year, CancellationToken ct = default)
    {
        return await _repository.GetForEmployeeAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            employeeId, year, ct);
    }
}