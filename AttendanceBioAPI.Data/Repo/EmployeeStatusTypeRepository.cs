using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class EmployeeStatusTypeRepository : IEmployeeStatusTypeRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public EmployeeStatusTypeRepository(
        ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<IEnumerable<EmployeeStatusType>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId)
    {
        const string sql = """
            SELECT
                EmployeeStatusTypeID AS EmployeeStatusTypeId,
                EmployeeStatusTypeDescription
            FROM dbo.PayrollEmployeeStatusType
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
            ORDER BY EmployeeStatusTypeDescription;
            """;

        using var connection = _sqlConnectionFactory.Create();

        return await connection.QueryAsync<EmployeeStatusType>(
            sql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            });
    }
}