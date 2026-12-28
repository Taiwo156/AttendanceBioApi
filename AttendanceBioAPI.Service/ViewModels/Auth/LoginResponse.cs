namespace AttendanceBioAPI.Service.ViewModels.Auth;

public class LoginResponse
{
    public string AccessToken { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }

    public UserProfileDto User { get; set; } = new();

    // Sent to the browser as an HttpOnly cookie, never in the response body.
    [System.Text.Json.Serialization.JsonIgnore]
    public string RefreshToken { get; set; } = string.Empty;

    [System.Text.Json.Serialization.JsonIgnore]
    public DateTime RefreshTokenExpiry { get; set; }
}



