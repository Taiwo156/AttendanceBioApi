using System.Security.Cryptography;
using System.Text;
using Dapper;
using System.Data;

namespace AttendanceBioAPI.Data.Helpers;

public class EmployeeIdGenerator
{
    private const string GetNextEmployeeNumberSql = @"
        SELECT ISNULL(
            MAX(
                CASE
                    WHEN ISNUMERIC(SUBSTRING(EmployeeID, 4, 50)) = 1
                    THEN CONVERT(INT, SUBSTRING(EmployeeID, 4, 50))
                    ELSE 0
                END
            ),
            0
        )
        FROM dbo.PayrollEmployees
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND UPPER(EmployeeID) LIKE 'EMP%';";

    private const string AcquireLockSql = @"
        DECLARE @LockResult INT;

        EXEC @LockResult = sp_getapplock
            @Resource = @Resource,
            @LockMode = 'Exclusive',
            @LockOwner = 'Transaction',
            @LockTimeout = 10000;

        SELECT @LockResult;";

    public async Task AcquireLockAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        string companyId,
        string divisionId,
        string departmentId)
    {
        var lockResource =
            $"EmployeeIdGeneration:{companyId}:{divisionId}:{departmentId}";

        using var sha256 = SHA256.Create();

        var resourceBytes =
            Encoding.UTF8.GetBytes(lockResource);

        var hashBytes =
            sha256.ComputeHash(resourceBytes);

        var lockKey =
            $"EmployeeIdGeneration:{Convert.ToHexString(hashBytes)}";

        var lockResult = await connection.ExecuteScalarAsync<int>(
            AcquireLockSql,
            new
            {
                Resource = lockKey
            },
            transaction);

        if (lockResult < 0)
        {
            throw new InvalidOperationException(
                "Unable to acquire the employee ID generation lock.");
        }
    }

    public async Task<string> GenerateNextIdAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        string companyId,
        string divisionId,
        string departmentId)
    {
        var maxNumber = await connection.ExecuteScalarAsync<int>(
            GetNextEmployeeNumberSql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            },
            transaction);

        return $"EMP{maxNumber + 1:D3}";
    }
}