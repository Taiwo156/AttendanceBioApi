using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class EmployeeTypeRepository : IEmployeeTypeRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public EmployeeTypeRepository(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<IEnumerable<EmployeeType>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId)
    {
        const string sql = """
            SELECT
                EmployeeTypeID AS EmployeeTypeId,
                EmployeeTypeDescription
            FROM dbo.PayrollEmployeeType
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
            ORDER BY EmployeeTypeDescription;
            """;

        using var connection = _sqlConnectionFactory.Create();

        return await connection.QueryAsync<EmployeeType>(
            sql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            });
    }
}