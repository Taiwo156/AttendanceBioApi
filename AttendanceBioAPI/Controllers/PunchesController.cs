using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service;
using AttendanceBioApi.Data.Database;
using Dapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
public class PunchesController : ControllerBase
{
    private readonly ISqlConnectionFactory _factory;
    private readonly ICurrentUserService _currentUser;

    public PunchesController(ISqlConnectionFactory factory, ICurrentUserService currentUser)
    {
        _factory = factory;
        _currentUser = currentUser;
    }

    [HttpGet("punches")]
    [HasPermission(Permissions.AttendanceView)]
    public async Task<IActionResult> Get([FromQuery] string employeeId, [FromQuery] DateTime date, CancellationToken ct)
    {
        var user = _currentUser.GetCurrentUser();
        using var connection = _factory.Create();
        await connection.OpenAsync(ct);

        var rows = await connection.QueryAsync(new CommandDefinition(@"
            SELECT p.PunchTime AS punchTime, p.PunchState AS punchState, d.DeviceName AS deviceName
            FROM dbo.PayrollEmployees e
            JOIN dbo.BiometricDevice d
              ON d.CompanyID = e.CompanyID AND d.DivisionID = e.DivisionID AND d.DepartmentID = e.DepartmentID
            JOIN dbo.BiometricPunch p
              ON p.DeviceSerial = d.SerialNumber
             AND p.Pin = COALESCE(NULLIF(LTRIM(RTRIM(e.EmployeeBiometricID)), ''), e.EmployeeID)
            WHERE e.CompanyID = @CompanyId AND e.DivisionID = @DivisionId AND e.DepartmentID = @DepartmentId
              AND e.EmployeeID = @employeeId
              AND p.PunchTime >= @from AND p.PunchTime < @to
            ORDER BY p.PunchTime",
            new { user.CompanyId, user.DivisionId, user.DepartmentId, employeeId, from = date.Date, to = date.Date.AddDays(1) },
            cancellationToken: ct));

        return Ok(rows);
    }
}