namespace AttendanceBioAPI.Data.Auth;

/// <summary>
/// A database trigger copies a PayrollEmployees row over its dbo.Users row on every update,
/// so anything changed on a login must be written to the employee row as well.
/// </summary>
internal static class LoginEmployeeSync
{
    /// <summary>
    /// Run after changing dbo.Users, in the same transaction. Expects @CompanyId, @DivisionId,
    /// @DepartmentId and @Username. <paramref name="extraAssignments"/> starts with a comma.
    /// </summary>
    public static string Sql(string extraAssignments = "") => $"""
        UPDATE p SET
            EmployeePassword = u.Password,
            EmployeePasswordOld = LEFT(u.OldPassword, 15),
            EmployeePasswordDate = u.PasswordChangedDate,
            EmployeePasswordExpires = u.PasswordExpires,
            RoleId = u.RoleId,
            ActiveYN = u.Active{extraAssignments}
        FROM dbo.PayrollEmployees p
        INNER JOIN dbo.Users u
            ON u.CompanyID = p.CompanyID AND u.DivisionID = p.DivisionID
           AND u.DepartmentID = p.DepartmentID AND u.Username = p.EmployeeID
        WHERE p.CompanyID = @CompanyId AND p.DivisionID = @DivisionId
          AND p.DepartmentID = @DepartmentId AND p.EmployeeID = @Username;
        """;
}
