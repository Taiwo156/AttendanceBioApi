using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Auth;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models.Requests;


namespace AttendanceBioAPI.Service.Interfaces
{
    public interface IEmployeeStatusService
    {
        Task<QueryFilterResult<EmployeeStatus>> GetAllAsync(
            ListFilterRequest request,
            AuthenticatedUser loggedInUser,
            CancellationToken cancellationToken = default);
    }
}
