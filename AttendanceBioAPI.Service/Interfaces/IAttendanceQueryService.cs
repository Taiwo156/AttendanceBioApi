using AttendanceBioApi.Models;
using AttendanceBioAPI.Service.ViewModels;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioAPI.Service.Interfaces;

public interface IAttendanceQueryService
{
    Task<CurrentStatusResponse> GetCurrentStatusAsync(string? deviceId);
    Task<IEnumerable<EmployeeReportDto>> GetReportAsync(DateTime from, DateTime to, string? employeeId, string? deviceId);
    Task<string> GetLeavesAsync(string? startDate, string? endDate);
}

