using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class CompanyBranchRepository : ICompanyBranchRepository
{
    private readonly ISqlConnectionFactory _sqlConnectionFactory;

    public CompanyBranchRepository(ISqlConnectionFactory sqlConnectionFactory)
    {
        _sqlConnectionFactory = sqlConnectionFactory;
    }

    public async Task<IEnumerable<CompanyBranch>> GetAllAsync(
        string companyId,
        string divisionId,
        string departmentId)
    {
        const string sql = """
            SELECT
                BranchCode,
                BranchName
            FROM dbo.CompanyBranch
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
            ORDER BY BranchName;
            """;

        using var connection = _sqlConnectionFactory.Create();

        return await connection.QueryAsync<CompanyBranch>(
            sql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            });
    }
}