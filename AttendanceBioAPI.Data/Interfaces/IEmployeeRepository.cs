using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;

namespace AttendanceBioAPI.Data.Interfaces;

public interface IEmployeeRepository
{
    Task<QueryFilterResult<Employee>> GetAllAsync(
    string companyId,
    string divisionId,
    string departmentId,
    ListFilterRequest request,
    CancellationToken cancellationToken = default);

    Task<Employee?> GetByIdAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string employeeId);

    Task<bool> ExistsAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string employeeId);

    Task<bool> CreateAsync(Employee employee);

    Task UpdateAsync(Employee employee);

    Task DeleteAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string employeeId);


    Task<bool> ExistsByBiometricIdAsync(
        string companyId,
        string divisionId,
        string departmentId,
        string biometricId);

    Task<Employee?> GetByBiometricIdAsync(
    string companyId,
    string divisionId,
    string departmentId,
    string biometricId);

    Task<IReadOnlyList<LineManagerCandidate>> GetLineManagerCandidatesAsync(
    string companyId,
    string divisionId,
    string departmentId,
    string? excludeEmployeeId,
    CancellationToken cancellationToken = default);
}