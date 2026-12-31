namespace AttendanceBioAPI.Service.Interfaces;

public sealed record Notification(
    string Id, string Kind, string Reference, string Title, string Status, string? Comment, DateTime At);

public interface INotificationService
{
    /// <summary>Recent approvals and rejections of the signed-in user's requests.</summary>
    Task<IReadOnlyList<Notification>> GetMineAsync();
}
