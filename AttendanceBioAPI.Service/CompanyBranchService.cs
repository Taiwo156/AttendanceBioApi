using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Service.Interfaces;


namespace AttendanceBioAPI.Service
{
    public class CompanyBranchService : ICompanyBranchService
    {
        private readonly ICompanyBranchRepository _repository;
        private readonly ICurrentUserService _currentUserService;

        public CompanyBranchService(
            ICompanyBranchRepository repository,
            ICurrentUserService currentUserService)
        {
            _repository = repository;
            _currentUserService = currentUserService;
        }

        public Task<IEnumerable<CompanyBranch>> GetAllAsync()
        {
            return _repository.GetAllAsync(
                _currentUserService.CompanyId,
                _currentUserService.DivisionId,
                _currentUserService.DepartmentId);
        }
    }
}
