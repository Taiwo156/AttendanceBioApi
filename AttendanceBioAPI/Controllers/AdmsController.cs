using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Biometric;
using AttendanceBioAPI.Service;
using AttendanceBioAPI.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace AttendanceBioApi.Controllers;

[ApiController]
[Route("iclock")]
[AllowAnonymous]
public class AdmsController : ControllerBase
{
    private readonly ILogger<AdmsController> _logger;
    private readonly IBiometricDeviceRepository _deviceRepo;
    private readonly IAdmsService _admsService;
    private readonly IAdmsDeviceTracker _deviceTracker;

    private static readonly string[] TimestampFormats =
    [
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-dd HH:mm",
        "yyyy/MM/dd HH:mm:ss"
    ];

    public AdmsController(
        ILogger<AdmsController> logger,
        IBiometricDeviceRepository deviceRepo,
        IAdmsService admsService,
        IAdmsDeviceTracker deviceTracker)
    {
        _logger = logger;
        _deviceRepo = deviceRepo;
        _admsService = admsService;
        _deviceTracker = deviceTracker;
    }

    [HttpGet("cdata")]
    public IActionResult Handshake([FromQuery] string SN, [FromQuery] string? options)
    {
        _deviceTracker.TrackPing(SN);

        if (!string.Equals(options, "all", StringComparison.OrdinalIgnoreCase))
        {
            return Content("OK", "text/plain");
        }

        var response = $"GET OPTION FROM: {SN}\n" +
                       "Stamp=0\n" +
                       "OpStamp=0\n" +
                       "ErrorDelay=30\n" +
                       "Delay=10\n" +
                       "TransTimes=00:00;14:00\n" +
                       "TransInterval=1\n" +
                       "TransFlag=AttLog\tOpLog\tAttPhoto\tEnrollUser\tChgUser\tEnrollFP\tChgFP\tUserPic\n" +
                       "TimeZone=1\n" +
                       "Realtime=1\n" +
                       "Encrypt=0\n";

        return Content(response, "text/plain");
    }

    [HttpPost("cdata")]
    [HttpPost("cdata.aspx")]
    [HttpPost("querydata")]
    public async Task<IActionResult> PostCdata([FromQuery] string SN, [FromQuery] string? table, [FromQuery] string? tablename)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync();

        _logger.LogInformation("ADMS POST SN={SN} Table={Table} Length={Length}", SN, table, body.Length);

        _deviceTracker.TrackPing(SN);

        table ??= string.Equals(tablename, "user", StringComparison.OrdinalIgnoreCase) ? "USERINFO" : tablename;

        var device = await _deviceRepo.GetBySerialNumberAsync(SN);

        if (device == null)
        {
            _logger.LogWarning("ADMS push from unregistered device {SN}", SN);
            return StatusCode(403);
        }

        if (string.Equals(table, "USERINFO", StringComparison.OrdinalIgnoreCase))
        {
            var users = ParseUserInfoBody(body);
            if (users.Count > 0)
                await _deviceRepo.UpsertDeviceUsersAsync(SN, users);

            return Content("OK", "text/plain");
        }

        if (string.Equals(table, "OPERLOG", StringComparison.OrdinalIgnoreCase))
        {
            var users = ParseOperLogUsers(body);
            if (users.Count > 0)
                await _deviceRepo.UpsertDeviceUsersAsync(SN, users);

            return Content("OK", "text/plain");
        }

        if (string.Equals(table, "options", StringComparison.OrdinalIgnoreCase))
        {
            return Content("OK", "text/plain");
        }

        if (!string.Equals(table, "ATTLOG", StringComparison.OrdinalIgnoreCase))
            return Content("OK", "text/plain");

        var lines = body.Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries);
        var processed = 0;

        foreach (var line in lines)
        {
            var fields = line.Trim().Split(['\t', ' '], StringSplitOptions.RemoveEmptyEntries);

            if (fields.Length < 3) continue;

            if (!DateTime.TryParseExact(
                    $"{fields[1]} {fields[2]}",
                    TimestampFormats,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var punchTime))
            {
                _logger.LogWarning("Unparseable punch line from {SN}: {Line}", SN, line);
                continue;
            }

            var punchState = fields.Length > 3 ? fields[3] : "0";

            try
            {
                await _deviceRepo.SavePunchAsync(SN, fields[0], punchTime, punchState);
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number is 2627 or 2601)
            {
                _logger.LogInformation("Duplicate punch from {SN}", SN);
            }
            try
            {
                await _admsService.ProcessAdmsAttendanceAsync(device, line);
                processed++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process punch for PIN {Pin} at {PunchTime} from {SN}", fields[0], punchTime, SN);
            }
        }

        return Content($"OK: {processed}", "text/plain");
    }

    [HttpGet("getrequest")]
    public async Task<IActionResult> GetRequest([FromQuery] string SN)
    {
        _deviceTracker.TrackPing(SN);

        var commands = await _deviceRepo.GenerateAndConsumeCommandsAsync(SN);
        _logger.LogInformation("ADMS GETREQUEST SN={SN} HasCommands={Has}",
            SN, !string.Equals(commands, "OK", StringComparison.OrdinalIgnoreCase));

        return Content(string.IsNullOrWhiteSpace(commands) ? "OK" : commands, "text/plain");
    }

    [HttpPost("devicecmd")]
    public async Task<IActionResult> PostDeviceCmd([FromQuery] string SN)
    {
        _deviceTracker.TrackPing(SN);

        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync();
        _logger.LogInformation("ADMS DEVICECMD SN={SN} Body={Body}", SN, body);

        return Content("OK", "text/plain");
    }

    private static List<BiometricDeviceUser> ParseUserInfoBody(string body)
    {
        var list = new List<BiometricDeviceUser>();

        foreach (var line in body.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0) continue;

            var pin = ExtractValue(trimmed, "PIN=");
            var name = ExtractValue(trimmed, "Name=");

            if (string.IsNullOrWhiteSpace(pin))
            {
                var parts = trimmed.Split('\t');
                if (parts.Length >= 2)
                {
                    pin = parts[0].Trim();
                    name ??= parts[1].Trim();
                }
                else
                {
                    var sp = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                    if (sp.Length >= 2)
                    {
                        pin = sp[0].Trim();
                        name ??= sp[1].Trim();
                    }
                }
            }

            if (string.IsNullOrWhiteSpace(pin)) continue;

            list.Add(new BiometricDeviceUser
            {
                BiometricId = pin.Trim(),
                Name = name?.Trim(),
                IsEnabled = true
            });
        }

        return list;
    }

    private static List<BiometricDeviceUser> ParseOperLogUsers(string body)
    {
        var list = new List<BiometricDeviceUser>();

        foreach (var line in body.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = line.Trim();
            if (trimmed.Length == 0) continue;

            if (!trimmed.StartsWith("USER ", StringComparison.OrdinalIgnoreCase)) continue;

            var pin = ExtractValue(trimmed, "PIN=");
            var name = ExtractValue(trimmed, "Name=");

            if (string.IsNullOrWhiteSpace(pin)) continue;

            list.Add(new BiometricDeviceUser
            {
                BiometricId = pin.Trim(),
                Name = name?.Trim(),
                IsEnabled = true
            });
        }

        return list;
    }

    private static string? ExtractValue(string line, string key)
    {
        var idx = line.IndexOf(key, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return null;

        var start = idx + key.Length;
        if (start >= line.Length) return null;

        var tab = line.IndexOf('\t', start);
        if (tab >= 0)
            return line.Substring(start, tab - start).Trim();

        if (key.Equals("PIN=", StringComparison.OrdinalIgnoreCase))
        {
            var space = line.IndexOf(' ', start);
            if (space >= 0)
                return line.Substring(start, space - start).Trim();
        }

        return line[start..].Trim();
    }
}