using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Security;
using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service.Auth;
using AttendanceBioAPI.Service.Interfaces;
using DocumentFormat.OpenXml.Office2016.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Text.RegularExpressions;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/attendance")]
[Authorize]
public class AttendanceController : ControllerBase
{
    private static readonly Regex DateFormat =
        new(@"^\d{4}-\d{2}-\d{2}$", RegexOptions.Compiled);

    private readonly IAttendanceQueryService _queryService;
    private readonly IBiometricDeviceRepository _biometricDeviceRepository;
    private readonly ILogger<AttendanceController> _logger;
    private readonly ICurrentUserService _currentUserService;

    public AttendanceController(
        IAttendanceQueryService queryService,
        IBiometricDeviceRepository biometricDeviceRepository,
        ILogger<AttendanceController> logger,
        ICurrentUserService currentUserService
        )
    {
        _queryService = queryService;
        _biometricDeviceRepository = biometricDeviceRepository;
        _logger = logger;
        _currentUserService = currentUserService;
    }

    [HttpGet("current-status")]
    [HasPermission(Permissions.AttendanceView)]
    public async Task<IActionResult> GetCurrentStatus([FromQuery] string? deviceId)
    {
        try
        {
            var result = await _queryService.GetCurrentStatusAsync(deviceId);

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = "Current attendance status retrieved successfully.",
                Data = result
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve current attendance status.");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = ex.Message,
                    Data = null
                });
        }
    }

    [HttpGet("report")]
    [HasPermission(Permissions.ReportsView)]
    public async Task<IActionResult> GetReport([FromQuery] string from, [FromQuery] string to, [FromQuery] string? employeeId, [FromQuery] string? deviceId)
    {
        if (string.IsNullOrWhiteSpace(from) ||
            string.IsNullOrWhiteSpace(to) ||
            !DateFormat.IsMatch(from) ||
            !DateFormat.IsMatch(to))
        {
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "from and to are required and must use the format YYYY-MM-DD.",
                Data = null
            });
        }

        if (!DateTime.TryParse(
                $"{from} 00:00:00",
                out var localFrom) ||
            !DateTime.TryParse(
                $"{to} 23:59:59",
                out var localTo))
        {
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "Invalid date range.",
                Data = null
            });
        }

        if (localFrom > localTo)
        {
            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "The from date cannot be later than the to date.",
                Data = null
            });
        }

        try
        {
            var result = await _queryService.GetReportAsync(
                localFrom,
                localTo,
                employeeId,
                deviceId
                );

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = "Attendance report retrieved successfully.",
                Data = result
            });
        }
        catch (Exception ex)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = ex.Message,
                    Data = null
                });
        }
    }



    [HttpGet("leaves")]
    [HasPermission(Permissions.LeaveView)]
    public async Task<IActionResult> GetLeaves(
        [FromQuery] string? startDate,
        [FromQuery] string? endDate)
    {
        try
        {
            var result = await _queryService.GetLeavesAsync(
                startDate,
                endDate);

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = "Leave records retrieved successfully.",
                Data = result
            });
        }
        catch (Exception ex)
        {
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = ex.Message,
                    Data = null
                });
        }
    }

    [HttpGet("sites")]
    [HasPermission(Permissions.AttendanceView)]
    public async Task<IActionResult> GetAttendanceSites(
        [FromQuery] ListFilterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var devices =
                await _biometricDeviceRepository.GetAllForSyncAsync(
                    cancellationToken);

            var sites = devices
                .Where(x => x.Enabled)
                .Where(x => !string.IsNullOrWhiteSpace(x.BranchCode))
                .Select(x => new
                {
                    companyId = x.CompanyId,
                    siteId = x.BranchCode,
                    siteName = string.IsNullOrWhiteSpace(x.BranchName)
                        ? x.BranchCode
                        : x.BranchName
                })
                .Distinct()
                .OrderBy(x => x.companyId)
                .ThenBy(x => x.siteId)
                .ToList();

            _logger.LogInformation(
                "Attendance sites retrieved. Count={Count}",
                sites.Count);

            return Ok(sites);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to retrieve attendance sites.");

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "Failed to retrieve attendance sites."
                });
        }
    }
}