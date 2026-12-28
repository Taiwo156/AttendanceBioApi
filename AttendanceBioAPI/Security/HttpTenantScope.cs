using AttendanceBioAPI.Data.Interfaces;

namespace AttendanceBioApi.Security;

public sealed class HttpTenantScope : ITenantScope
{
    private readonly IHttpContextAccessor _http;

    public HttpTenantScope(IHttpContextAccessor http) => _http = http;

    public string DivisionId => _http.HttpContext?.User.FindFirst("divisionId")?.Value ?? string.Empty;

    public string DepartmentId => _http.HttpContext?.User.FindFirst("departmentId")?.Value ?? string.Empty;
}
