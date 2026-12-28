using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Security;
using AttendanceBioApi.Common.Responses;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/company")]
[Authorize]
public class CompanyController : ControllerBase
{
    private readonly ICompanyService _service;

    public CompanyController(ICompanyService service)
    {
        _service = service;
    }

    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile(CancellationToken ct)
    {
        var profile = await _service.GetProfileAsync(ct);

        if (profile is null)
            return NotFound(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "404",
                Message = "Company not found.",
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Company profile retrieved.",
            Data = profile
        });
    }

    [HttpPut("profile")]
    [HasPermission(Permissions.SettingsManage)]
    public async Task<IActionResult> UpdateProfile(
        [FromBody] UpdateCompanyProfileRequest request)
    {
        var result = await _service.UpdateProfileAsync(request);

        if (!result.Success)
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = result.Message,
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = result.Message,
            Data = null
        });
    }

    [HttpGet("standard")]
    public async Task<IActionResult> GetStandard(CancellationToken ct)
    {
        var standard = await _service.GetStandardAsync(ct);

        if (standard is null)
        {
            standard = new AttendanceBioAPI.Data.Models.CompanyStandard
            {
                CompanyId = string.Empty,
                DivisionId = string.Empty,
                DepartmentId = string.Empty,
                CompanyStdId = "DEFAULT"
            };
        }

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Company settings retrieved.",
            Data = standard
        });
    }

    [HttpPut("standard")]
    [HasPermission(Permissions.SettingsManage)]
    public async Task<IActionResult> UpdateStandard(
        [FromBody] UpdateCompanyStandardRequest request)
    {
        var result = await _service.UpdateStandardAsync(request);

        if (!result.Success)
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = result.Message,
                Data = null
            });

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = result.Message,
            Data = null
        });
    }

    [HttpPost("logo")]
    [HasPermission(Permissions.SettingsManage)]
    public async Task<IActionResult> UploadLogo(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = "No file uploaded." });

        var extension = Path.GetExtension(file.FileName).ToLower();
        if (extension != ".png" && extension != ".jpg" && extension != ".jpeg" && extension != ".svg")
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = "Invalid file format. Allowed: PNG, JPG, SVG." });

        if (file.Length > 2 * 1024 * 1024) // 2MB limit
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = "File exceeds the 2MB limit." });

        // Create a unique filename
        var fileName = $"{Guid.NewGuid()}{extension}";

        // Save to wwwroot/uploads/logos
        var folderPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "logos");
        if (!Directory.Exists(folderPath))
            Directory.CreateDirectory(folderPath);

        var filePath = Path.Combine(folderPath, fileName);
        using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        // Return the relative URL
        var url = $"/uploads/logos/{fileName}";

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Logo uploaded successfully.",
            Data = new { url, fileName = file.FileName }
        });
    }

    [HttpGet("all")]
    [HasPermission(Permissions.CompaniesManage)]
    public async Task<IActionResult> GetAllCompanies(
    [FromQuery] ListFilterRequest request,
    CancellationToken ct)
    {
        var result = await _service.GetAllCompaniesAsync(request, ct);

        return Ok(new StatusMessage<object>
        {
            Status = "Success",
            Code = "200",
            Message = "Companies retrieved successfully.",
            Data = result.Items,
            Total = result.Total,
            Page = result.Page,
            Limit = result.Limit
        });
    }

    [HttpPost("create")]
    [HasPermission(Permissions.CompaniesManage)]
    public async Task<IActionResult> CreateCompany([FromBody] CreateCompanyRequest request)
    {
        var result = await _service.CreateCompanyAsync(request);

        if (!result.Success)
            return BadRequest(new StatusMessage<object> { Status = "Failed", Code = "400", Message = result.Message });

        return Ok(new StatusMessage<object> { Status = "Success", Code = "200", Message = result.Message });
    }
}