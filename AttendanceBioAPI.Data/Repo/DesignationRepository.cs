using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class DesignationRepository : IDesignationRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public DesignationRepository(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<IEnumerable<Designation>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId)
    {
        const string sql = """
            SELECT
                DesignationID AS DesignationId,
                DesignDescription
            FROM dbo.PayrollHRPayrollDesignation
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
            ORDER BY DesignDescription;
            """;

        using var connection = _sqlConnectionFactory.Create();

        return await connection.QueryAsync<Designation>(
            sql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            });
    }
}