using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Data.Models.Requests;
using System;
using System.Collections.Generic;
using System.Text;

namespace AttendanceBioAPI.Data.Interfaces
{
    public interface ILeaveTypeRepository
    {
        Task<QueryFilterResult<LeaveType>> GetAllAsync(
            string companyId, string divisionId, string departmentId,
            ListFilterRequest request, CancellationToken ct = default);

        Task<LeaveType?> GetByIdAsync(
            string companyId, string divisionId, string departmentId, string leaveTypeId);

        Task<bool> ExistsAsync(
            string companyId, string divisionId, string departmentId, string leaveTypeId);

        Task<bool> CreateAsync(LeaveType leaveType);
        Task UpdateAsync(LeaveType leaveType);
        Task DeleteAsync(
            string companyId, string divisionId, string departmentId, string leaveTypeId);
    }
}
