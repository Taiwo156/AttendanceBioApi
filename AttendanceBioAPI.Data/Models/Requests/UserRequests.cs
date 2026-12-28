using System.ComponentModel.DataAnnotations;

namespace AttendanceBioAPI.Data.Models.Requests;

public class SaveUserRequest
{
    [StringLength(50)]
    public string? FirstName { get; set; }

    [StringLength(36)]
    public string? LastName { get; set; }

    [EmailAddress, StringLength(60)]
    public string? Email { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    public bool Active { get; set; } = true;
}

public class CreateUserRequest : SaveUserRequest
{
    [Required, StringLength(36, MinimumLength = 2)]
    [RegularExpression(@"^[A-Za-z0-9._\-]+$", ErrorMessage = "Username may contain letters, numbers, dot, dash and underscore.")]
    public string Username { get; set; } = string.Empty;

    [Required, StringLength(15, MinimumLength = 8, ErrorMessage = "Password must be 8 to 15 characters.")]
    public string Password { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    [Required, StringLength(15, MinimumLength = 8, ErrorMessage = "Password must be 8 to 15 characters.")]
    public string Password { get; set; } = string.Empty;
}

public class UserAccount
{
    public string Username { get; set; } = string.Empty;
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public bool Active { get; set; }
    public List<string> Roles { get; set; } = new();
    public DateTime? LastSignIn { get; set; }
}
