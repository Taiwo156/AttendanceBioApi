using System.Globalization;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;

namespace AttendanceBioAPI.Service;

public class NotificationService : INotificationService
{
    private readonly INotificationRepository _repository;
    private readonly IWorkflowRepository _people;
    private readonly ICurrentUserService _current;

    public NotificationService(INotificationRepository repository, IWorkflowRepository people, ICurrentUserService current)
    {
        _repository = repository;
        _people = people;
        _current = current;
    }

    public async Task<IReadOnlyList<Notification>> GetMineAsync()
    {
        var tenant = new Tenant(_current.CompanyId, _current.DivisionId, _current.DepartmentId);
        var me = await _people.GetSameAsAsync(tenant, _current.Username);

        return (await _repository.GetDecisionsAsync(tenant, me))
            .Select(n => new Notification(
                $"{n.Kind}:{n.Reference}:{n.At.Ticks}", n.Kind, n.Reference, Title(n), n.Status, n.Comment, n.At))
            .ToList();
    }

    private static string Title(DecisionNotice n) => n.Kind switch
    {
        "Loan" => $"{n.Detail} for {n.Subject}",
        "Salary" => $"Salary change for {n.Subject}",
        "Payment" => $"Bank and rent details for {n.Subject}",
        "Leave" => $"Leave request for {n.Subject}",
        _ => DateTime.TryParse(n.Detail, CultureInfo.InvariantCulture, out var month)
            ? $"{month.ToString("MMMM yyyy", CultureInfo.InvariantCulture)} payroll"
            : "Payroll run"
    };
}
