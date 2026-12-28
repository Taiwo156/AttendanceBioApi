using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Models;

namespace AttendanceBioAPI.Service.Interfaces;

public enum StepOutcome { NoWorkflow, Refused, Advanced, Final }

public record StepDecision(StepOutcome Outcome, string Message, int StepId = 0);

public interface IWorkflowService
{
    Task<IReadOnlyList<WorkflowStep>> GetLeaveStepsAsync();
    Task SaveLeaveStepsAsync(IReadOnlyList<WorkflowStep> steps);
    Task<ApproverOptions> GetApproverOptionsAsync();

    /// <summary>Starts, or restarts, approval using the steps that apply to this many days.</summary>
    Task StartAsync(LeaveRequest leave);

    Task CloseAsync(string requestId);
    Task RemoveAsync(string requestId);

    /// <summary>Sets WaitingFor and CanDecide on the pending requests.</summary>
    Task DescribeAsync(IReadOnlyCollection<LeaveRequest> requests);

    Task<IReadOnlyList<ProgressStep>> GetProgressAsync(LeaveRequest leave);

    /// <summary>True when the current user is an approver on any step of the request.</summary>
    Task<bool> IsApproverAsync(LeaveRequest leave);

    /// <summary>Records the current user's decision on the current step.</summary>
    Task<StepDecision> DecideAsync(LeaveRequest leave, bool approve, string? comment);

    Task ReopenAsync(int stepId);
}
