using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Service.Interfaces;


namespace AttendanceBioAPI.Service
{
    public class EmployeeStatusTypeService : IEmployeeStatusTypeService
    {
        private readonly IEmployeeStatusTypeRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public EmployeeStatusTypeService(
            IEmployeeStatusTypeRepository repository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }

        public Task<IEnumerable<EmployeeStatusType>> GetAllAsync()
        {
            return _repository.GetAllAsync(
                _currentUserService.CompanyId,
                _currentUserService.DivisionId,
                _currentUserService.DepartmentId);
        }
    }
}
