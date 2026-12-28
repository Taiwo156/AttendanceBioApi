using System.ComponentModel.DataAnnotations;

namespace AttendanceBioAPI.Data.Models;

public static class ApproverTypes
{
    public const string LineManager = "LineManager";
    public const string Role = "Role";
    public const string User = "User";
}

public class WorkflowStep
{
    public int StepNo { get; set; }
    public string ApproverType { get; set; } = ApproverTypes.LineManager;
    public string? ApproverValue { get; set; }

    [Range(1, 365)]
    public int? MinDays { get; set; }
}

public class SaveWorkflowRequest
{
    [Required, MaxLength(10, ErrorMessage = "A workflow can have at most 10 steps.")]
    public List<WorkflowStep> Steps { get; set; } = new();
}

/// <summary>One step of one request's approval.</summary>
public class RequestStep
{
    public int Id { get; set; }
    public string RequestId { get; set; } = string.Empty;
    public int StepNo { get; set; }
    public string ApproverType { get; set; } = string.Empty;
    public string? ApproverValue { get; set; }
    public string Status { get; set; } = "Pending";
    public string? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? Comment { get; set; }
}

public class ApproverRole
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

public class ApproverLogin
{
    public string Username { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int? RoleId { get; set; }
}

public record ApproverOptions(IReadOnlyList<ApproverRole> Roles, IReadOnlyList<ApproverLogin> Users);

/// <summary>A step as shown on a request's timeline.</summary>
public record ProgressStep(
    int StepNo, string Approver, string Status, string? DecidedBy, DateTime? DecidedAt, string? Comment);
