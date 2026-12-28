using System.Security.Cryptography;
using System.Text;
using Dapper;
using System.Data;

namespace AttendanceBioAPI.Data.Helpers;

public class EmployeeIdGenerator
{
    private const int MaxDevicePin = 999999999;

    private const string GetMaxNumberSql = @"
        SELECT ISNULL(MAX(Number), 0)
        FROM (
            SELECT TRY_CAST(LTRIM(RTRIM(EmployeeID)) AS INT) AS Number
            FROM dbo.PayrollEmployees
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
            UNION ALL
            SELECT TRY_CAST(LTRIM(RTRIM(EmployeeBiometricID)) AS INT)
            FROM dbo.PayrollEmployees
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
        ) ids;";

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

        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(lockResource));

        var lockKey =
            $"EmployeeIdGeneration:{Convert.ToHexString(hashBytes)}";

        var lockResult = await connection.ExecuteScalarAsync<int>(
            AcquireLockSql,
            new { Resource = lockKey },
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
            GetMaxNumberSql,
            new
            {
                CompanyId = companyId,
                DivisionId = divisionId,
                DepartmentId = departmentId
            },
            transaction);

        if (maxNumber >= MaxDevicePin)
        {
            throw new InvalidOperationException(
                "The employee number limit for biometric devices has been reached.");
        }

        return (maxNumber + 1).ToString();
    }
}