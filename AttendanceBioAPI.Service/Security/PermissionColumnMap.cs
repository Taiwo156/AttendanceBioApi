namespace AttendanceBioAPI.Service.Security;

public static class PermissionColumnMap
{
    public static readonly string[] AllAccessFlags = { "SSIsExecutive" };

    public static readonly IReadOnlyDictionary<string, string[]> Map =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            [Permissions.EmployeesView] = new[] { "EMView", "OEView", "HRPayEmpView" },
            [Permissions.EmployeesManage] = new[] { "EMAdd", "EMEdit", "EMDelete",
                                                     "HRPayEmpAdd", "HRPayEmpEdit", "HRPayEmpDelete" },
            [Permissions.DevicesView] = new[] { "ADView", "OEView" },
            [Permissions.DevicesManage] = new[] { "ADSetup", "OEEdit" },
            [Permissions.AttendanceView] = new[] { "OEView", "EMView" },
            [Permissions.ReportsView] = new[] { "EMReports", "OEReports", "ADReports" },
            [Permissions.LeaveView] = new[] { "OEView", "EMView", "SSisHR" },
            [Permissions.LeaveManage] = new[] { "SSCanApproveLeave", "SSisHR" },
            [Permissions.CompaniesManage] = new[] { "ADSetup" },
            [Permissions.SettingsManage] = new[] { "ADSetup" },
            [Permissions.UsersManage] = new[] { "ADSecurity" },
            [Permissions.RolesManage] = new[] { "ADSecurity", "SSIsExecutive" },
        };
}