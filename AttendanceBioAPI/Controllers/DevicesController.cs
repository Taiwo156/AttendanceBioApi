using AttendanceBioAPI.Service.Security;
using AttendanceBioApi.Security;
using AttendanceBioAPI.Data.Models.Biometric;
using AttendanceBioApi.Common.Responses;
using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Data.Models.Requests;
using AttendanceBioApi.Models;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Request;
using AttendanceBioAPI.Data.Models.Requests;
using AttendanceBioAPI.Service;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("api/devices")]
[Authorize]

public class DevicesController : ControllerBase
{
    private readonly IBiometricDeviceRepository _repository;
    private readonly ILogger<DevicesController> _logger;
    private readonly IBiometricDeviceFactory _deviceFactory;
    private readonly IDeviceSyncService _deviceSyncService;
    private readonly ICurrentUserService _currentUserService;
    private readonly IEmployeeService _employeeService;

    public DevicesController(
        IBiometricDeviceRepository repository,
        ILogger<DevicesController> logger,
        IBiometricDeviceFactory deviceFactory,
        IDeviceSyncService deviceSyncService,
        ICurrentUserService currentUserService,
        IEmployeeService employeeService
        )
    {
        _repository = repository;
        _logger = logger;
        _deviceFactory = deviceFactory;
        _deviceSyncService = deviceSyncService;
        _currentUserService = currentUserService;
        _employeeService = employeeService;
    }

    [HttpGet]
    [HasPermission(Permissions.DevicesView, Permissions.EmployeesManage)]
    public async Task<ActionResult<StatusMessage<IReadOnlyList<BiometricDevice>>>>
    GetAll(
        [FromQuery] ListFilterRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            var loggedInUser = _currentUserService.GetCurrentUser();

            var result = await _repository.GetAllAsync(
                request,
                loggedInUser,
                cancellationToken);

            return Ok(new StatusMessage<IReadOnlyList<BiometricDevice>>
            {
                Status = "Success",
                Code = "200",
                Message = "Biometric devices retrieved successfully.",
                Data = result.Items,
                Total = result.Total,
                Page = result.Page,
                Limit = result.Limit
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to retrieve biometric devices.");

            return StatusCode(
                500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "Failed to retrieve biometric devices.",
                    Data = null
                });
        }
    }

    [HttpGet("{deviceId}")]
    [HasPermission(Permissions.DevicesView)]
    public async Task<ActionResult<StatusMessage<BiometricDevice>>>
        GetById(
            string deviceId,
            CancellationToken cancellationToken)
    {
        try
        {
            var device = await _repository.GetByIdAsync(
                deviceId,
                cancellationToken);

            if (device is null)
            {
                return NotFound(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "404",
                        Message = "Biometric device not found.",
                        Data = null
                    });
            }

            return Ok(new StatusMessage<BiometricDevice>
            {
                Status = "Success",
                Code = "200",
                Message = "Biometric device retrieved successfully.",
                Data = device
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to retrieve biometric device {DeviceId}.",
                deviceId);

            return StatusCode(500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "Failed to retrieve biometric device.",
                    Data = null
                });
        }
    }

    [HttpPost]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<ActionResult<StatusMessage<BiometricDevice>>>
        Create(
            [FromBody] BiometricDeviceRequest request,
            CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.DeviceName))
            {
                return BadRequest(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "Device name is required.",
                        Data = null
                    });
            }

            if (string.IsNullOrWhiteSpace(request.CompanyId) ||
                string.IsNullOrWhiteSpace(request.DivisionId) ||
                string.IsNullOrWhiteSpace(request.DepartmentId) ||
                string.IsNullOrWhiteSpace(request.BranchCode))
            {
                return BadRequest(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "Company, division, department and branch are required.",
                        Data = null
                    });
            }



            var device = new BiometricDevice
            {
                DeviceId = Guid.NewGuid().ToString(),

                CompanyId = request.CompanyId.Trim(),
                DivisionId = request.DivisionId.Trim(),
                DepartmentId = request.DepartmentId.Trim(),
                BranchCode = request.BranchCode.Trim(),

                DeviceName = request.DeviceName.Trim(),
                Manufacturer = request.Manufacturer.Trim(),
                Model = request.Model.Trim(),
                SerialNumber = request.SerialNumber.Trim(),

                DeviceNumber = request.DeviceNumber,
                DeviceType = request.DeviceType.Trim(),

                IpAddress = request.IpAddress.Trim(),
                Port = request.Port <= 0 ? 4370 : request.Port,
                CommKey = request.CommKey,

                RequireAuthKey = request.RequireAuthKey,
                AuthKey = request.AuthKey?.Trim(),

                ConnectionMode = request.ConnectionMode,

                Enabled = request.Enabled,
                AutomaticSync = request.AutomaticSync
            };

            var created = await _repository.CreateAsync(
                device,
                cancellationToken);

            return StatusCode(201,
                new StatusMessage<BiometricDevice>
                {
                    Status = "Success",
                    Code = "201",
                    Message = "Biometric device created successfully.",
                    Data = created
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to create biometric device.");

            return StatusCode(500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "Failed to create biometric device.",
                    Data = null
                });
        }
    }

    [HttpPut("{deviceId}")]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<ActionResult<StatusMessage<object>>> Update(string deviceId, [FromBody] BiometricDeviceRequest request, CancellationToken cancellationToken)
    {
        try
        {
            var existing = await _repository.GetByIdAsync(
                deviceId,
                cancellationToken);

            if (existing is null)
            {
                return NotFound(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "404",
                        Message = "Biometric device not found.",
                        Data = null
                    });
            }

            existing.CompanyId = request.CompanyId.Trim();
            existing.DivisionId = request.DivisionId.Trim();
            existing.DepartmentId = request.DepartmentId.Trim();
            existing.BranchCode = request.BranchCode.Trim();

            existing.DeviceName = request.DeviceName.Trim();
            existing.Manufacturer = request.Manufacturer.Trim();
            existing.Model = request.Model.Trim();
            existing.SerialNumber = request.SerialNumber.Trim();

            existing.DeviceNumber = request.DeviceNumber;
            existing.DeviceType = request.DeviceType.Trim();

            existing.IpAddress = request.IpAddress.Trim();
            existing.Port = request.Port <= 0 ? 4370 : request.Port;
            existing.CommKey = request.CommKey;

            existing.RequireAuthKey = request.RequireAuthKey;
            existing.AuthKey = request.AuthKey?.Trim();

            existing.Enabled = request.Enabled;
            existing.AutomaticSync = request.AutomaticSync;
            existing.ConnectionMode = request.ConnectionMode;

            var updated = await _repository.UpdateAsync(existing, cancellationToken);
            _logger.LogInformation("UPDATE DEVICE RESULT: DeviceId={DeviceId}, Updated={Updated}",
                                deviceId,
                                updated);

            if (!updated)
            {
                return NotFound(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "404",
                        Message = "Biometric device could not be updated.",
                        Data = null
                    });
            }

            return Ok(
                new StatusMessage<BiometricDevice>
                {
                    Status = "Success",
                    Code = "200",
                    Message = "Biometric device updated successfully.",
                    Data = existing
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to update biometric device {DeviceId}.",
                deviceId);

            return StatusCode(500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "Failed to update biometric device.",
                    Data = null
                });
        }
    }

    [HttpDelete("{deviceId}")]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<ActionResult<StatusMessage<object>>>
        Delete(
            string deviceId,
            CancellationToken cancellationToken)
    {
        try
        {
            var deleted = await _repository.DeleteAsync(
                deviceId,
                cancellationToken);

            if (!deleted)
            {
                return NotFound(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "404",
                        Message = "Biometric device not found.",
                        Data = null
                    });
            }

            return Ok(
                new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = "Biometric device deleted successfully.",
                    Data = null
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to delete biometric device {DeviceId}.",
                deviceId);

            return StatusCode(500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "Failed to delete biometric device.",
                    Data = null
                });
        }
    }

    [HttpPost("{deviceId}/test-connection")]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<ActionResult<StatusMessage<object>>>
    TestConnection(string deviceId, [FromServices] IBiometricDeviceFactory deviceFactory, CancellationToken cancellationToken)
    {
        try
        {
            var device = await deviceFactory.CreateAsync(
                deviceId,
                cancellationToken);

            if (device is null)
            {
                return NotFound(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "404",
                        Message = "Biometric device not found.",
                        Data = null
                    });
            }

            var connected = await device.ConnectAsync(
                cancellationToken);

            if (!connected)
            {
                return StatusCode(
                    503,
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "503",
                        Message = "Could not connect to the biometric device.",
                        Data = null
                    });
            }

            await device.DisconnectAsync();

            return Ok(
                new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = "Biometric device connection successful.",
                    Data = new
                    {
                        DeviceId = deviceId
                    }
                });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(
                499,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "499",
                    Message = "Biometric device connection was cancelled.",
                    Data = null
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to test biometric device {DeviceId}.",
                deviceId);

            return StatusCode(
                500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "An error occurred while testing the biometric device connection.",
                    Data = null
                });
        }
    }

    [HttpPost("test-connection")]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<ActionResult<StatusMessage<object>>>
    TestConnectionBeforeSave([FromBody] BiometricDeviceRequest request, [FromServices] IBiometricDeviceFactory deviceFactory, CancellationToken cancellationToken)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Manufacturer))
            {
                return BadRequest(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "Biometric manufacturer is required.",
                        Data = null
                    });
            }

            if (string.IsNullOrWhiteSpace(request.IpAddress))
            {
                return BadRequest(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "IP address is required.",
                        Data = null
                    });
            }

            if (request.Port <= 0)
            {
                return BadRequest(
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "A valid device port is required.",
                        Data = null
                    });
            }

            var temporaryDevice = new BiometricDevice
            {
                DeviceId = Guid.NewGuid().ToString(),

                CompanyId = request.CompanyId?.Trim() ?? string.Empty,
                DivisionId = request.DivisionId?.Trim() ?? string.Empty,
                DepartmentId = request.DepartmentId?.Trim() ?? string.Empty,
                BranchCode = request.BranchCode?.Trim() ?? string.Empty,

                DeviceName = request.DeviceName?.Trim() ?? "Connection Test",
                Manufacturer = request.Manufacturer.Trim(),
                Model = request.Model?.Trim() ?? string.Empty,
                SerialNumber = request.SerialNumber?.Trim() ?? string.Empty,

                DeviceNumber = request.DeviceNumber,
                DeviceType = request.DeviceType?.Trim() ?? string.Empty,

                IpAddress = request.IpAddress.Trim(),
                Port = request.Port,
                CommKey = request.CommKey,

                Enabled = true,
                AutomaticSync = false
            };

            var device = deviceFactory.CreateForTest(
                temporaryDevice);

            var connected = await device.ConnectAsync(
                cancellationToken);

            if (!connected)
            {
                return StatusCode(
                    503,
                    new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "503",
                        Message = "Could not connect to the biometric device.",
                        Data = null
                    });
            }

            await device.DisconnectAsync();

            return Ok(
                new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = "Biometric device connection successful.",
                    Data = new
                    {
                        IpAddress = request.IpAddress,
                        Port = request.Port,
                        Manufacturer = request.Manufacturer
                    }
                });
        }
        catch (OperationCanceledException)
        {
            return StatusCode(
                499,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "499",
                    Message = "Biometric device connection was cancelled.",
                    Data = null
                });
        }
        catch (NotSupportedException ex)
        {
            _logger.LogWarning(
                ex,
                "Unsupported biometric manufacturer during connection test.");

            return BadRequest(
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "400",
                    Message = ex.Message,
                    Data = null
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to test biometric device connection before save.");

            return StatusCode(
                500,
                new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "500",
                    Message = "An error occurred while testing the biometric device connection.",
                    Data = null
                });
        }
    }

    [HttpPost("{deviceId}/test-attendance")]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<IActionResult> TestAttendance(
    string deviceId,
    CancellationToken cancellationToken)
    {
        try
        {
            var device = await _deviceFactory.CreateAsync(
                deviceId,
                cancellationToken);

            if (device is null)
            {
                return NotFound(new
                {
                    message = $"Biometric device '{deviceId}' was not found."
                });
            }

            var connected = await device.ConnectAsync(cancellationToken);

            if (!connected)
            {
                return StatusCode(503, new
                {
                    message = "Could not connect to biometric device."
                });
            }

            try
            {
                var punches = await device.GetAttendancePunchesAsync(
                    cancellationToken);

                return Ok(new
                {
                    message = "Attendance records retrieved successfully.",
                    count = punches.Count,
                    data = punches
                });
            }
            finally
            {
                await device.DisconnectAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to read attendance records from biometric device {DeviceId}",
                deviceId);

            return StatusCode(500, new
            {
                message = ex.Message,
                type = ex.GetType().FullName
            });
        }
    }

    [HttpGet("sync-status")]
    [HasPermission(Permissions.DevicesView)]
    public async Task<ActionResult<IReadOnlyCollection<DeviceSyncStatus>>> GetSyncStatus([FromQuery] ListFilterRequest request,
       CancellationToken cancellationToken)
    {
        try
        {
            var statuses = await _deviceSyncService.GetStatusesAsync(
                cancellationToken);

            return Ok(statuses);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(
                StatusCodes.Status408RequestTimeout,
                new
                {
                    message = "The request was cancelled or timed out."
                });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to retrieve biometric device sync statuses.");

            return StatusCode(
                StatusCodes.Status500InternalServerError,
                new
                {
                    message = "Unable to retrieve device sync status."
                });
        }
    }

    [HttpPost("{deviceId}/sync")]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<IActionResult> SyncDevice(
        [FromRoute] string deviceId,
        CancellationToken cancellationToken)
    {
        try
        {
            var result = await _deviceSyncService.SyncDeviceAsync(deviceId, true, cancellationToken);

            if (result.Status == "NotFound")
            {
                return NotFound(new { status = "error", code = "404", message = result.Message });
            }

            if (result.Status == "Busy")
            {
                return Conflict(new { status = "error", code = "409", message = result.Message });
            }

            return Ok(new
            {
                status = "success",
                code = "200",
                message = "Sync executed completed.",
                data = result
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status408RequestTimeout, new
            {
                status = "error",
                code = "408",
                message = "The sync request timed out or was cancelled."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Manual sync failed for device {DeviceId}", deviceId);
            return StatusCode(StatusCodes.Status500InternalServerError, new
            {
                status = "error",
                code = "500",
                message = "An internal error occurred during sync."
            });
        }
    }


    [HttpGet("{deviceId}/users")]
    [HasPermission(Permissions.DevicesView, Permissions.EmployeesManage)]
    public async Task<ActionResult<StatusMessage<object>>> GetRegisteredUsers(
        string deviceId,
        CancellationToken cancellationToken)
    {
        try
        {
            var currentUser = _currentUserService.GetCurrentUser();

            var configuredDevice = await _repository.GetByIdAsync(
                deviceId,
                cancellationToken);

            if (configuredDevice is null ||
                !string.Equals(configuredDevice.CompanyId, currentUser.CompanyId,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(configuredDevice.DivisionId, currentUser.DivisionId,
                    StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(configuredDevice.DepartmentId, currentUser.DepartmentId,
                    StringComparison.OrdinalIgnoreCase))
            {
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = "Biometric device not found."
                });
            }

            if (string.Equals(configuredDevice.ConnectionMode, "Push", StringComparison.OrdinalIgnoreCase))
            {
                var serial = configuredDevice.SerialNumber ?? string.Empty;
                var stored = await _repository.GetStoredDeviceUsersAsync(serial, cancellationToken);
                var latest = stored.Count > 0 ? stored.Max(x => x.LastSeenAt) : null;

                if (stored.Count == 0 || latest is null || latest < DateTime.Now.AddMinutes(-5))
                {
                    await _repository.TriggerQueryUsersAsync(serial, cancellationToken);
                }

                var users = new List<object>();

                foreach (var user in stored)
                {
                    var employee = await _employeeService.GetByBiometricIdAsync(user.BiometricId);
                    var name = user.Name ?? string.Empty;
                    var parts = name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);

                    users.Add(new
                    {
                        DeviceUserId = user.BiometricId,
                        EmployeeBiometricId = user.BiometricId,
                        EmployeeName = name,
                        EmployeeFirstname = parts.Length > 0 ? parts[0] : name,
                        EmployeeOthername = parts.Length > 1 ? parts[1] : null,
                        Linked = employee is not null,
                        LinkedEmployeeId = employee?.EmployeeId,
                        DeviceId = configuredDevice.DeviceId,
                        DeviceName = configuredDevice.DeviceName,
                        UserSerialNumber = user.UserSerialNumber,
                        IsEnabled = user.IsEnabled
                    });
                }

                return Ok(new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = stored.Count > 0
                        ? "Device users retrieved."
                        : "User list requested from device. It will appear after the device's next poll (~10 s).",
                    Total = users.Count,
                    Data = new
                    {
                        DeviceId = configuredDevice.DeviceId,
                        DeviceName = configuredDevice.DeviceName,
                        Count = users.Count,
                        Users = users,
                        Pending = stored.Count == 0
                    }
                });
            }

            var device = await _deviceFactory.CreateAsync(
                deviceId,
                cancellationToken);

            if (device is null)
            {
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = "Unable to create the biometric device connection."
                });
            }

            var connected = await device.ConnectAsync(cancellationToken);

            if (!connected)
            {
                return StatusCode(503, new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "503",
                    Message = "Could not connect to the biometric device."
                });
            }

            try
            {
                var deviceUsers = await device.GetRegisteredUsersAsync(
                    cancellationToken);

                var users = new List<object>();

                foreach (var user in deviceUsers)
                {
                    var employee = await _employeeService.GetByBiometricIdAsync(
                        user.BiometricId);

                    users.Add(new
                    {
                        user.UserSerialNumber,
                        user.BiometricId,
                        user.Name,
                        user.IsEnabled,
                        Linked = employee is not null,
                        LinkedEmployeeId = employee?.EmployeeId
                    });
                }

                return Ok(new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = "Registered device users retrieved successfully.",
                    Total = users.Count,
                    Data = new
                    {
                        DeviceId = deviceId,
                        DeviceName = configuredDevice.DeviceName,
                        Count = users.Count,
                        Users = users
                    }
                });
            }
            finally
            {
                await device.DisconnectAsync();
            }
        }
        catch (OperationCanceledException)
            when (cancellationToken.IsCancellationRequested)
        {
            return StatusCode(408, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "408",
                Message = "The request was cancelled."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Failed to retrieve registered users for device {DeviceId}.",
                deviceId);

            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "An error occurred while retrieving registered device users."
            });
        }
    }

    [HttpPost("{deviceId}/push-employees")]
    [HasPermission(Permissions.DevicesManage, Permissions.EmployeesManage)]
    public async Task<IActionResult> PushEmployees(
    string deviceId,
    [FromBody] PushEmployeesRequest? request,
    CancellationToken cancellationToken)
    {
        try
        {
            var device = await _repository.GetByIdAsync(deviceId, cancellationToken);
            if (device is null)
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = "Device not found."
                });

            List<string>? pins = null;
            if (request?.EmployeeIds is not null)
            {
                pins = request.EmployeeIds
                    .Where(id => !string.IsNullOrWhiteSpace(id))
                    .Select(id => id.Trim())
                    .Distinct()
                    .ToList();

                if (pins.Count == 0)
                    return BadRequest(new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "Select at least one employee."
                    });
            }

            if (string.Equals(device.ConnectionMode, "Push", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(device.SerialNumber))
                    return BadRequest(new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "Device serial number is required for Push mode."
                    });

                var queued = await _repository.TriggerSyncAsync(
                    device.SerialNumber, pins, cancellationToken);

                if (!queued)
                    return StatusCode(503, new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "503",
                        Message = "Could not queue the push for the device."
                    });

                return Ok(new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = pins is null
                        ? "All active employees queued. Device will receive them on its next poll (~10 s)."
                        : $"{pins.Count} employee(s) queued. Device will receive them on its next poll (~10 s).",
                    Data = new { DeviceId = deviceId, Mode = "Push", Count = pins?.Count }
                });
            }

            // LAN / Pull mode
            var candidates = await _repository.GetActiveEmployeesForDeviceAsync(
                    device.CompanyId, device.DivisionId, device.DepartmentId, cancellationToken);

            var employees = candidates
                .Where(e => pins is null || pins.Contains(e.EmployeeId, StringComparer.OrdinalIgnoreCase))
                .Select((e, i) =>
                {
                    var name = string.IsNullOrWhiteSpace(e.EmployeeName)
                        ? $"{e.EmployeeFirstname} {e.EmployeeOthername}".Trim()
                        : e.EmployeeName.Trim();

                    return new BiometricDeviceUser
                    {
                        BiometricId = (string.IsNullOrWhiteSpace(e.EmployeeBiometricId) ? e.EmployeeId : e.EmployeeBiometricId).Trim(),
                        Name = name.Length > 24 ? name[..24] : name,
                        UserSerialNumber = i + 1,
                        IsEnabled = true
                    };
                })
                .ToList();

            if (employees.Count == 0)
                return Ok(new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = "No active employees to push."
                });

            var driver = await _deviceFactory.CreateAsync(deviceId, cancellationToken);
            if (driver is null)
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = "Driver could not be created."
                });

            var connected = await driver.ConnectAsync(cancellationToken);
            if (!connected)
                return StatusCode(503, new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "503",
                    Message = "Could not connect to device."
                });

            try
            {
                var success = await driver.PushUsersAsync(employees, cancellationToken);
                return Ok(new StatusMessage<object>
                {
                    Status = success ? "Success" : "PartialSuccess",
                    Code = "200",
                    Message = success
                        ? $"{employees.Count} employee(s) pushed successfully."
                        : "Some employees could not be pushed. Check device logs.",
                    Data = new { Pushed = employees.Count, Success = success }
                });
            }
            finally
            {
                await driver.DisconnectAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Push employees failed for {DeviceId}", deviceId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "An error occurred while pushing employees."
            });
        }
    }

    [HttpPost("{deviceId}/clear-employees")]
    [HasPermission(Permissions.DevicesManage)]
    public async Task<IActionResult> ClearEmployees(
        string deviceId,
        CancellationToken cancellationToken)
    {
        try
        {
            var device = await _repository.GetByIdAsync(deviceId, cancellationToken);
            if (device is null)
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = "Device not found."
                });

            if (string.Equals(device.ConnectionMode, "Push", StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(device.SerialNumber))
                    return BadRequest(new StatusMessage<object>
                    {
                        Status = "Failed",
                        Code = "400",
                        Message = "Device serial number is required for Push mode."
                    });

                await _repository.TriggerDeleteAsync(device.SerialNumber, null, cancellationToken);

                return Ok(new StatusMessage<object>
                {
                    Status = "Success",
                    Code = "200",
                    Message = "Delete-all queued. Device will clear users on its next poll (~10 s).",
                    Data = new { DeviceId = deviceId, Mode = "Push" }
                });
            }

            return BadRequest(new StatusMessage<object>
            {
                Status = "Failed",
                Code = "400",
                Message = "clear-employees is only implemented for Push mode in this build."
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Clear employees failed for {DeviceId}", deviceId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "An error occurred while clearing employees."
            });
        }
    }


    [HttpPost("test-push-serial")]
    [HasPermission(Permissions.DevicesManage)]
    public IActionResult TestPushSerial(
    [FromQuery] string serialNumber,
    [FromServices] IAdmsDeviceTracker deviceTracker)
    {
        if (string.IsNullOrWhiteSpace(serialNumber))
            return BadRequest(new StatusMessage<object> { Status = "Failed", Message = "Serial number is required." });

        try
        {
            var lastPing = deviceTracker.GetLastPing(serialNumber.Trim());

            if (lastPing == null)
            {
                return Ok(new StatusMessage<object>
                {
                    Status = "Failed",
                    Message = "Could not connect to the device. Ensure the Serial Number is correct and the device is configured to push to this server."
                });
            }

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Message = $"Device is online! Last checked in: {lastPing:MMM dd, HH:mm} UTC",
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to test push serial {Serial}", serialNumber);
            return StatusCode(500, new StatusMessage<object> { Status = "Failed", Message = "Internal server error." });
        }
    }

    [HttpGet("{deviceId}/push-candidates")]
    [HasPermission(Permissions.DevicesManage, Permissions.EmployeesManage)]
    public async Task<ActionResult<StatusMessage<object>>> GetPushCandidates(
    string deviceId,
    CancellationToken cancellationToken)
    {
        try
        {
            var device = await _repository.GetByIdAsync(deviceId, cancellationToken);
            if (device is null)
                return NotFound(new StatusMessage<object>
                {
                    Status = "Failed",
                    Code = "404",
                    Message = "Device not found."
                });

            var employees = await _repository.GetActiveEmployeesForDeviceAsync(
                device.CompanyId, device.DivisionId, device.DepartmentId, cancellationToken);

            return Ok(new StatusMessage<object>
            {
                Status = "Success",
                Code = "200",
                Message = "Active employees retrieved.",
                Total = employees.Count,
                Data = employees.Select(e => new
                {
                    e.EmployeeId,
                    e.EmployeeName,
                    e.EmployeeFirstname,
                    e.EmployeeOthername,
                    e.EmployeeBiometricId,
                    e.Department,
                    e.BranchCode,
                    e.ActiveYN
                }).ToList()
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve push candidates for {DeviceId}", deviceId);
            return StatusCode(500, new StatusMessage<object>
            {
                Status = "Failed",
                Code = "500",
                Message = "Failed to retrieve push candidates."
            });
        }
    }

}