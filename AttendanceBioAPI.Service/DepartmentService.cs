using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Service.Interfaces;

namespace AttendanceBioAPI.Service;

public class DepartmentService : IDepartmentService
{
    private readonly IDepartmentRepository _repository;
    private readonly ICurrentUserService _currentUserService;

    public DepartmentService(
        IDepartmentRepository repository,
        ICurrentUserService currentUserService)
    {
        _repository = repository;
        _currentUserService = currentUserService;
    }

    public Task<IEnumerable<Department>> GetAllAsync()
    {
        return _repository.GetAllAsync(
            _currentUserService.CompanyId,
            _currentUserService.DivisionId,
            _currentUserService.DepartmentId);
    }
}