namespace AttendanceBioAPI.Service.Security;

public sealed class PermissionInfo
{
    public string Key { get; init; } = string.Empty;
    public string Group { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
}

public static class Permissions
{
    public const string All = "*";

    public const string AttendanceView = "attendance.view";
    public const string ReportsView = "reports.view";
    public const string EmployeesView = "employees.view";
    public const string EmployeesManage = "employees.manage";
    public const string DevicesView = "devices.view";
    public const string DevicesManage = "devices.manage";
    public const string LeaveView = "leave.view";
    public const string LeaveManage = "leave.manage";
    public const string LeaveApprove = "leave.approve";
    public const string LeaveSelf = "leave.self";
    public const string CompaniesManage = "companies.manage";
    public const string SettingsManage = "settings.manage";
    public const string RolesManage = "roles.manage";
    public const string UsersManage = "users.manage";

    public static readonly IReadOnlyList<PermissionInfo> Catalog = new List<PermissionInfo>
    {
        new() { Key = AttendanceView,  Group = "Attendance",     Label = "View live attendance", Description = "See live punches and each employee's punch history." },
        new() { Key = ReportsView,     Group = "Attendance",     Label = "View reports",         Description = "Open and export attendance reports." },
        new() { Key = DevicesView,     Group = "Attendance",     Label = "View devices",         Description = "See biometric devices and their status." },
        new() { Key = DevicesManage,   Group = "Attendance",     Label = "Manage devices",       Description = "Add, edit, delete, sync devices and push or clear device users." },
        new() { Key = EmployeesView,   Group = "People",         Label = "View employees",       Description = "See the employee directory and details." },
        new() { Key = EmployeesManage, Group = "People",         Label = "Manage employees",     Description = "Add, edit, delete employees and pull or push them to devices." },
        new() { Key = LeaveView,       Group = "Leave",          Label = "View leave",           Description = "See leave requests, balances and leave types." },
        new() { Key = LeaveManage,     Group = "Leave",          Label = "Manage leave",         Description = "Approve requests and edit leave types and balances." },
        new() { Key = LeaveApprove,    Group = "Leave",          Label = "Approve team leave",   Description = "Approve or reject leave for direct reports only." },
        new() { Key = LeaveSelf,       Group = "Leave",          Label = "Request own leave",    Description = "Request, view and cancel your own leave." },
        new() { Key = CompaniesManage, Group = "Administration", Label = "Manage companies",     Description = "Create and edit companies and sites." },
        new() { Key = SettingsManage,  Group = "Administration", Label = "Manage settings",      Description = "Change company-wide settings." },
        new() { Key = UsersManage,     Group = "Administration", Label = "Manage users",         Description = "Create users, deactivate them and reset passwords." },
        new() { Key = RolesManage,     Group = "Administration", Label = "Manage access",        Description = "Change what other users can do." }
    };
}