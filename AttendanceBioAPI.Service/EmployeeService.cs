using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.ViewModels.Employees;

namespace AttendanceBioAPI.Service;

public class EmployeeService : IEmployeeService
{
    private readonly IEmployeeRepository _repository;
    private readonly ICurrentUserService _currentUserService;
    private readonly IUserAccountService _accounts;

    public EmployeeService(
        IEmployeeRepository repository,
        ICurrentUserService currentUserService,
        IUserAccountService accounts)
    {
        _repository = repository;
        _currentUserService = currentUserService;
        _accounts = accounts;
    }

    public async Task<QueryFilterResult<Employee>> GetAllAsync(
        ListFilterRequest request,
        CancellationToken cancellationToken = default)
    {
        return await _repository.GetAllAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            request,
            cancellationToken);
    }

    public async Task<Employee?> GetByIdAsync(string employeeId)
    {
        return await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            employeeId);
    }

    public async Task<(bool Success, string Message, string? EmployeeId)> CreateAsync(
        CreateEmployeeRequest request)
    {
        var employee = new Employee
        {
            CompanyId = _currentUserService.CompanyId,
            DivisionId = _currentUserService.DivisionId,
            DepartmentId = _currentUserService.DepartmentId,

            EmployeeId = request.EmployeeId?.Trim() ?? string.Empty,

            EmployeeTypeId = request.EmployeeTypeId,
            EmployeeUserName = request.EmployeeUserName,

            EmployeeName = request.EmployeeName,
            EmployeeFirstname = request.EmployeeFirstname,
            EmployeeOthername = request.EmployeeOthername,

            EmployeeEmailAddress = request.EmployeeEmailAddress,
            EmployeePhone = request.EmployeePhone,

            EmployeeDepartmentId = request.EmployeeDepartmentId,
            Department = request.Department,

            HireDate = request.HireDate,
            Birthday = request.Birthday,

            GenderId = request.GenderId,
            DesignationId = request.DesignationId,

            BranchCode = request.BranchCode,
            EmployeeBiometricId = request.EmployeeBiometricId,

            ActiveYN = request.ActiveYN ?? true
        };

        if (!string.IsNullOrWhiteSpace(request.EmployeeBiometricId))
        {
            var biometricExists = await _repository.ExistsByBiometricIdAsync(
                _currentUserService.CompanyId,
                _currentUserService.DivisionId,
                _currentUserService.DepartmentId,
                request.EmployeeBiometricId.Trim());

            if (biometricExists)
                return (false, "This biometric ID is already assigned to an employee.", null);
        }

        // ---- Line manager validation ----
        employee.LineManagerEmployeeId = string.IsNullOrWhiteSpace(request.LineManagerEmployeeId)
            ? null
            : request.LineManagerEmployeeId.Trim();

        if (!string.IsNullOrWhiteSpace(employee.LineManagerEmployeeId))
        {
            if (!string.IsNullOrWhiteSpace(employee.EmployeeId) &&
                string.Equals(employee.LineManagerEmployeeId, employee.EmployeeId, StringComparison.OrdinalIgnoreCase))
                return (false, "An employee cannot be their own line manager.", null);

            var manager = await _repository.GetByIdAsync(
                employee.CompanyId, employee.DivisionId, employee.DepartmentId,
                employee.LineManagerEmployeeId);

            if (manager == null)
                return (false, "Line manager not found in the same company/division/department.", null);

            if (manager.ActiveYN != true)
                return (false, "Line manager must be an active employee.", null);
        }

        var created = await _repository.CreateAsync(employee);
        if (!created)
            return (false, "An employee or user account with this ID already exists.", null);

        return (true, "Employee created successfully.", employee.EmployeeId);
    }

    public async Task<IReadOnlyList<BulkEmployeeCreateResult>> CreateBulkAsync(
        IReadOnlyList<CreateEmployeeRequest> requests)
    {
        var results = new List<BulkEmployeeCreateResult>();

        for (var i = 0; i < requests.Count; i++)
        {
            var request = requests[i];

            var result = new BulkEmployeeCreateResult
            {
                RowNumber = i + 1,
                RequestedEmployeeId = request.EmployeeId,
                EmployeeBiometricId = request.EmployeeBiometricId
            };

            try
            {
                var created = await CreateAsync(request);
                result.Success = created.Success;
                result.Message = created.Message;
                result.EmployeeId = created.EmployeeId;
            }
            catch
            {
                result.Success = false;
                result.Message = "An unexpected error occurred while creating this employee.";
            }

            results.Add(result);
        }

        return results;
    }

    public async Task<(bool Success, string Message)> UpdateAsync(
        string employeeId,
        UpdateEmployeeRequest request)
    {
        var employee = await _repository.GetByIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            employeeId);

        if (employee == null)
            return (false, "Employee not found.");

        employee.EmployeeTypeId = request.EmployeeTypeId;
        employee.EmployeeUserName = request.EmployeeUserName;

        employee.EmployeeName = request.EmployeeName;
        employee.EmployeeFirstname = request.EmployeeFirstname;
        employee.EmployeeOthername = request.EmployeeOthername;

        employee.EmployeeEmailAddress = request.EmployeeEmailAddress;
        employee.EmployeePhone = request.EmployeePhone;

        employee.EmployeeDepartmentId = request.EmployeeDepartmentId;
        employee.Department = request.Department;

        employee.HireDate = request.HireDate;
        employee.Birthday = request.Birthday;

        employee.GenderId = request.GenderId;
        employee.DesignationId = request.DesignationId;

        employee.BranchCode = request.BranchCode;
        employee.EmployeeBiometricId = request.EmployeeBiometricId;

        employee.ActiveYN = request.ActiveYN;

        employee.LineManagerEmployeeId = string.IsNullOrWhiteSpace(request.LineManagerEmployeeId)
            ? null
            : request.LineManagerEmployeeId.Trim();

        if (!string.IsNullOrWhiteSpace(employee.LineManagerEmployeeId))
        {
            if (string.Equals(employee.LineManagerEmployeeId, employee.EmployeeId, StringComparison.OrdinalIgnoreCase))
                return (false, "An employee cannot be their own line manager.");

            var manager = await _repository.GetByIdAsync(
                employee.CompanyId, employee.DivisionId, employee.DepartmentId,
                employee.LineManagerEmployeeId);

            if (manager == null)
                return (false, "Line manager not found in the same company/division/department.");

            if (manager.ActiveYN != true)
                return (false, "Line manager must be an active employee.");
        }

        var blocked = await _accounts.CheckEmployeeChangeAsync(
            employee.EmployeeId, deleting: false, stillActive: employee.ActiveYN == true);
        if (blocked != null)
            return (false, blocked);

        await _repository.UpdateAsync(employee);

        return (true, "Employee updated successfully.");
    }

    public async Task<(bool Success, string Message)> DeleteAsync(string employeeId)
    {
        var exists = await _repository.ExistsAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            employeeId);

        if (!exists)
            return (false, "Employee not found.");

        var blocked = await _accounts.CheckEmployeeChangeAsync(employeeId, deleting: true, stillActive: false);
        if (blocked != null)
            return (false, blocked);

        await _repository.DeleteAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            employeeId);

        return (true, "Employee deleted successfully.");
    }

    public async Task<Employee?> GetByBiometricIdAsync(string biometricId)
    {
        if (string.IsNullOrWhiteSpace(biometricId))
            return null;

        return await _repository.GetByBiometricIdAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            biometricId.Trim());
    }

    public async Task<IReadOnlyList<LineManagerCandidate>> GetLineManagerCandidatesAsync(
        string? excludeEmployeeId,
        CancellationToken cancellationToken = default)
    {
        return await _repository.GetLineManagerCandidatesAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId,
            excludeEmployeeId,
            cancellationToken);
    }
}