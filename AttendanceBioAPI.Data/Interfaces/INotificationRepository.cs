using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Data.Interfaces;

public interface INotificationRepository
{
    /// <summary>
    /// Decisions made by someone else, newest first, on requests these names submitted or that are about them.
    /// Read from the records themselves, so there is nothing extra to keep in step.
    /// </summary>
    Task<IReadOnlyList<DecisionNotice>> GetDecisionsAsync(Tenant tenant, IReadOnlyCollection<string> me);
}
