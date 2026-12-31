namespace AttendanceBioAPI.Service.Security;

public sealed record DefaultRole(string Name, int Level, string Description, string[] Permissions);

/// <summary>
/// Starter roles created per company by POST api/access/roles/defaults.
/// After creation they are ordinary roles and can be edited.
/// </summary>
public static class DefaultRoles
{
    public static readonly IReadOnlyList<DefaultRole> All = new List<DefaultRole>
    {
        new("Administrator", 100, "Full access to the company.",
            Permissions.Catalog.Select(p => p.Key).ToArray()),

        new("HR", 70, "Manages employees and leave.", new[]
        {
            Permissions.AttendanceView, Permissions.ReportsView,
            Permissions.EmployeesView, Permissions.EmployeesManage,
            Permissions.LeaveView, Permissions.LeaveManage, Permissions.LeaveSelf, Permissions.LoansRequest
        }),

        new("Line Manager", 40, "Sees the team and decides leave for direct reports.", new[]
        {
            Permissions.AttendanceView, Permissions.ReportsView,
            Permissions.EmployeesView,
            Permissions.LeaveView, Permissions.LeaveApprove, Permissions.LeaveSelf, Permissions.LoansRequest
        }),

        new("Finance Manager", 60, "Runs payroll: salaries, with attendance and leave to hand.", new[]
        {
            Permissions.AttendanceView, Permissions.ReportsView,
            Permissions.EmployeesView, Permissions.LeaveView,
            Permissions.LeaveSelf, Permissions.PayrollView, Permissions.PayrollManage,
            Permissions.PayrollApprove, Permissions.PayrollConfigure,
            Permissions.LoansView, Permissions.LoansRequest, Permissions.LoansManage, Permissions.LoansApprove
        }),

        new("Payroll Officer", 50, "Prepares salaries and payroll runs for approval.", new[]
        {
            Permissions.PayrollView, Permissions.PayrollManage, Permissions.LeaveSelf,
            Permissions.LoansView, Permissions.LoansRequest, Permissions.LoansManage
        }),

        new("Employee", 10, "Self-service: own leave only.", new[]
        {
            Permissions.LeaveSelf, Permissions.LoansRequest
        }),

        new("IT Administrator", 55, "Manages biometric devices.", new[]
        {
            Permissions.AttendanceView, Permissions.EmployeesView,
            Permissions.DevicesView, Permissions.DevicesManage, Permissions.LeaveSelf, Permissions.LoansRequest
        }),

        new("Auditor", 30, "Read-only access.", new[]
        {
            Permissions.AttendanceView, Permissions.ReportsView,
            Permissions.EmployeesView, Permissions.DevicesView,
            Permissions.LeaveView, Permissions.LoansView, Permissions.LoansRequest
        })
    };
}
