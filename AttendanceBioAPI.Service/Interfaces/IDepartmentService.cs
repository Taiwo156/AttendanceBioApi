using AttendanceBioApi.Models;


namespace AttendanceBioAPI.Service.Interfaces
{
    public interface IDepartmentService
    {
        Task<IEnumerable<Department>> GetAllAsync();
    }
}
