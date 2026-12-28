using System.ComponentModel.DataAnnotations;

namespace AttendanceBioApi.Data.Models.Requests;

public class SaveAccessRequest
{
    /// <summary>
    /// List of permission keys to grant to the user. 
    /// All items must be valid permission keys from the permission catalog.
    /// </summary>
    [Required(ErrorMessage = "Permissions list is required.")]
    [MinLength(1, ErrorMessage = "At least one permission must be specified.")]
    [MaxLength(50, ErrorMessage = "Cannot grant more than 50 permissions.")]
    public List<string> Permissions { get; set; } = new();
}