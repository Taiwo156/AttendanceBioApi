using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Service.Interfaces;

namespace AttendanceBioAPI.Service;

public class EmployeeTypeService : IEmployeeTypeService
{
    private readonly IEmployeeTypeRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public EmployeeTypeService(
        IEmployeeTypeRepository repository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public Task<IEnumerable<EmployeeType>> GetAllAsync()
    {
        return _repository.GetAllAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId);
    }
}