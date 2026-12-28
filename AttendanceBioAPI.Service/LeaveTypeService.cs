using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;

namespace AttendanceBioAPI.Service;

public class LeaveTypeService : ILeaveTypeService
{
    private readonly ILeaveTypeRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public LeaveTypeService(
        ILeaveTypeRepository repository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public async Task<QueryFilterResult<LeaveType>> GetAllAsync(
        ListFilterRequest request, CancellationToken ct = default)
    {
        return await _repository.GetAllAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request, ct);
    }

    public async Task<LeaveType?> GetByIdAsync(string leaveTypeId)
    {
        return await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            leaveTypeId);
    }

    public async Task<(bool Success, string Message)> CreateAsync(CreateLeaveTypeRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.LeaveTypeId))
            return (false, "Leave type code is required.");

        if (string.IsNullOrWhiteSpace(request.Description))
            return (false, "Leave type description is required.");

        var id = request.LeaveTypeId.Trim().ToUpperInvariant();

        var exists = await _repository.ExistsAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            id);

        if (exists)
            return (false, "A leave type with this code already exists.");

        var lt = new LeaveType
        {
            CompanyId = _currentUserService.CompanyId,
            DivisionId = _currentUserService.DivisionId,
            DepartmentId = _currentUserService.DepartmentId,
            LeaveTypeId = id,
            Description = request.Description.Trim(),
            Payable = request.Payable,
            OnPayroll = request.OnPayroll,
            CalcOnLeaveDays = request.CalcOnLeaveDays,
            MaximumDays = request.MaximumDays,
            MaxWorkingdays = request.MaxWorkingdays,
            UsagePeriod = request.UsagePeriod,
            LeaveGender = request.LeaveGender,
            PayTypeID = request.PayTypeID,
            CarryOver = request.CarryOver,
            ActiveYN = request.ActiveYN,
            ExcludeWeekends = request.ExcludeWeekends
        };

        var created = await _repository.CreateAsync(lt);
        return created
            ? (true, "Leave type created successfully.")
            : (false, "Failed to create leave type.");
    }

    public async Task<(bool Success, string Message)> UpdateAsync(
        string leaveTypeId, UpdateLeaveTypeRequest request)
    {
        if (string.IsNullOrWhiteSpace(leaveTypeId))
            return (false, "Leave type code is required.");

        var existing = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            leaveTypeId);

        if (existing is null)
            return (false, "Leave type not found.");

        existing.Description = request.Description?.Trim();
        existing.Payable = request.Payable;
        existing.OnPayroll = request.OnPayroll;
        existing.CalcOnLeaveDays = request.CalcOnLeaveDays;
        existing.MaximumDays = request.MaximumDays;
        existing.MaxWorkingdays = request.MaxWorkingdays;
        existing.UsagePeriod = request.UsagePeriod;
        existing.LeaveGender = request.LeaveGender;
        existing.PayTypeID = request.PayTypeID;
        existing.CarryOver = request.CarryOver;
        existing.ActiveYN = request.ActiveYN;
        existing.ExcludeWeekends = request.ExcludeWeekends;

        await _repository.UpdateAsync(existing);
        return (true, "Leave type updated successfully.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(string leaveTypeId)
    {
        var exists = await _repository.ExistsAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            leaveTypeId);

        if (!exists)
            return (false, "Leave type not found.");

        await _repository.DeleteAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            leaveTypeId);

        return (true, "Leave type deleted successfully.");
    }
}