using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.ViewModels.Employees;

namespace AttendanceBioAPI.Service.Interfaces;

public interface IEmployeeService
{
    Task<QueryFilterResult<Employee>> GetAllAsync(
    ListFilterRequest request,
    CancellationToken cancellationToken = default);

    Task<Employee?> GetByIdAsync(string employeeId);

    Task<(bool Success, string Message, string? EmployeeId)> CreateAsync(
        CreateEmployeeRequest request);

    Task<(bool Success, string Message)> UpdateAsync(
        string employeeId,
        UpdateEmployeeRequest request);

    Task<(bool Success, string Message)> DeleteAsync(
        string employeeId);


    Task<IReadOnlyList<BulkEmployeeCreateResult>> CreateBulkAsync(
        IReadOnlyList<CreateEmployeeRequest> requests);

    Task<Employee?> GetByBiometricIdAsync(string biometricId);

    Task<IReadOnlyList<LineManagerCandidate>> GetLineManagerCandidatesAsync(
    string? excludeEmployeeId,
    CancellationToken cancellationToken = default);
}