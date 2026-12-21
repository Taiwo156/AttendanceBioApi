using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Auth;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;

namespace AttendanceBioAPI.Service;

public class EmployeeStatusService : IEmployeeStatusService
{
    private readonly IEmployeeStatusRepository _repository;

    public EmployeeStatusService(
        IEmployeeStatusRepository repository)
    {
        _repository = repository;
    }

    public Task<QueryFilterResult<EmployeeStatus>> GetAllAsync(
        ListFilterRequest request,
        AuthenticatedUser loggedInUser,
        CancellationToken cancellationToken = default)
    {
        return _repository.GetAllAsync(
            request,
            loggedInUser,
            cancellationToken);
    }
}