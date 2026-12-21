using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class DepartmentRepository : IDepartmentRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public DepartmentRepository(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<IEnumerable<Department>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId)
    {
        const string sql = """
            SELECT
                DepartmentID AS DepartmentId,
                DepartmentName,
                DepartmentDescription
            FROM dbo.Departments
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
            ORDER BY DepartmentName;
            """;

        using var connection = _sqlConnectionFactory.Create();

        return await connection.QueryAsync<Department>(
            sql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            });
    }
}