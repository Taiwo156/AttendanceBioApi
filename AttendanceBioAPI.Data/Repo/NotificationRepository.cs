using AttendanceBioApi.Data.Database;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using Dapper;

namespace AttendanceBioAPI.Data.Repo;

public class NotificationRepository : INotificationRepository
{
    private readonly ISqlConnectionFactory _factory;

    public NotificationRepository(ISqlConnectionFactory factory) => _factory = factory;

    // Requesters hear of approvals and rejections. The employee concerned also hears of their own loans,
    // leave and approved pay changes, but not of a pay proposal that was turned down.
    private const string Sql = """
        SELECT TOP 30 * FROM (
            SELECT 'Loan' AS Kind, CAST(l.Id AS nvarchar(60)) AS Reference, ISNULL(e.EmployeeName, l.EmployeeID) AS Subject,
                   t.Name AS Detail, CASE WHEN l.Status = 'Rejected' THEN 'Rejected' ELSE 'Approved' END AS Status,
                   l.DecisionComment AS Comment, l.DecidedAt AS At
            FROM dbo.StaffLoans l
            INNER JOIN dbo.LoanTypes t ON t.Id = l.LoanTypeId
            LEFT JOIN dbo.PayrollEmployees e ON e.CompanyID = l.CompanyID AND e.DivisionID = l.DivisionID
                AND e.DepartmentID = l.DepartmentID AND e.EmployeeID = l.EmployeeID
            WHERE l.CompanyID = @CompanyId AND l.DivisionID = @DivisionId AND l.DepartmentID = @DepartmentId
              AND l.Status IN ('Active', 'Completed', 'Rejected') AND l.DecidedBy NOT IN @Me
              AND (l.RequestedBy IN @Me OR l.EmployeeID IN @Me)

            UNION ALL
            SELECT 'Salary', h.EmployeeID, ISNULL(e.EmployeeName, h.EmployeeID), NULL, h.Status, h.DecisionComment, h.DecidedAt
            FROM dbo.PayrollSalaryHistory h
            LEFT JOIN dbo.PayrollEmployees e ON e.CompanyID = h.CompanyID AND e.DivisionID = h.DivisionID
                AND e.DepartmentID = h.DepartmentID AND e.EmployeeID = h.EmployeeID
            WHERE h.CompanyID = @CompanyId AND h.DivisionID = @DivisionId AND h.DepartmentID = @DepartmentId
              AND h.Status IN ('Approved', 'Rejected') AND h.DecidedBy NOT IN @Me
              AND (h.ChangedBy IN @Me OR (h.Status = 'Approved' AND h.EmployeeID IN @Me))

            UNION ALL
            SELECT 'Payment', p.EmployeeID, ISNULL(e.EmployeeName, p.EmployeeID), NULL, p.Status, p.DecisionComment, p.DecidedAt
            FROM dbo.PayrollPaymentChanges p
            LEFT JOIN dbo.PayrollEmployees e ON e.CompanyID = p.CompanyID AND e.DivisionID = p.DivisionID
                AND e.DepartmentID = p.DepartmentID AND e.EmployeeID = p.EmployeeID
            WHERE p.CompanyID = @CompanyId AND p.DivisionID = @DivisionId AND p.DepartmentID = @DepartmentId
              AND p.Status IN ('Approved', 'Rejected') AND p.DecidedBy NOT IN @Me
              AND (p.ChangedBy IN @Me OR (p.Status = 'Approved' AND p.EmployeeID IN @Me))

            UNION ALL
            -- Leave decisions are stamped in UTC; the rest use the server's local time.
            SELECT 'Leave', d.HeaderLeaveID, ISNULL(d.EmployeeName, d.EmployeeID), d.LeaveType, d.Status, d.NotesB,
                   DATEADD(minute, DATEDIFF(minute, GETUTCDATE(), GETDATE()), d.ApprovedDate)
            FROM dbo.PayrollHRPayrollLeaveDetail d
            WHERE d.CompanyID = @CompanyId AND d.DivisionID = @DivisionId AND d.DepartmentID = @DepartmentId
              AND d.Status IN ('Approved', 'Rejected') AND ISNULL(d.ApprovedBy, '') NOT IN @Me
              AND (d.EnteredBy IN @Me OR d.EmployeeID IN @Me)

            UNION ALL
            SELECT 'Payroll', CAST(r.Id AS nvarchar(60)), NULL, CONVERT(nvarchar(10), r.PeriodMonth, 23), 'Approved',
                   r.DecisionComment, r.ApprovedAt
            FROM dbo.PayrollRuns r
            WHERE r.CompanyID = @CompanyId AND r.DivisionID = @DivisionId AND r.DepartmentID = @DepartmentId
              AND r.Status = 'Approved' AND r.SubmittedBy IN @Me AND r.ApprovedBy NOT IN @Me

            UNION ALL
            -- A rejected run goes back to draft, so the time comes from the audit trail.
            SELECT 'Payroll', CAST(r.Id AS nvarchar(60)), NULL, CONVERT(nvarchar(10), r.PeriodMonth, 23), 'Rejected',
                   r.DecisionComment, a.EntryDate
            FROM dbo.PayrollRuns r
            INNER JOIN dbo.AuditTrail a ON a.CompanyID = r.CompanyID
                AND a.TransactionNumber = CONCAT('payroll:run:', r.Id) AND a.FieldChanged = 'RejectPayrollRun'
            WHERE r.CompanyID = @CompanyId AND r.DivisionID = @DivisionId AND r.DepartmentID = @DepartmentId
              AND r.Status = 'Draft' AND r.SubmittedBy IN @Me
        ) notices
        WHERE At >= DATEADD(day, -60, GETDATE())
        ORDER BY At DESC
        """;

    public async Task<IReadOnlyList<DecisionNotice>> GetDecisionsAsync(Tenant tenant, IReadOnlyCollection<string> me)
    {
        using var connection = _factory.Create();
        return (await connection.QueryAsync<DecisionNotice>(
            Sql, new { tenant.CompanyId, tenant.DivisionId, tenant.DepartmentId, Me = me.ToArray() })).ToList();
    }
}
