using AttendanceBioApi.Models;


namespace AttendanceBioAPI.Service.Interfaces
{
    public interface IDesignationService 
    {
        Task<IEnumerable<Designation>> GetAllAsync();
    }
}
