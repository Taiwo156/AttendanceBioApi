using System.Security.Claims;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models;
using AttendanceBioAPI.Service.Interfaces;
using AttendanceBioAPI.Service.Security;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace AttendanceBioAPI.Service;

public class PermissionService : IPermissionService
{
    private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

    private readonly IPermissionRepository _repository;
    private readonly IRoleRepository _roleRepository;
    private readonly IMemoryCache _cache;
    private readonly IAuditLogService _auditLog;
    private readonly ILogger<PermissionService> _logger;
    private readonly HashSet<string> _bootstrapAdmins;

    public PermissionService(
        IPermissionRepository repository,
        IRoleRepository roleRepository,
        IMemoryCache cache,
        IAuditLogService auditLog,
        ILogger<PermissionService> logger,
        IConfiguration configuration)
    {
        _repository = repository;
        _roleRepository = roleRepository;
        _cache = cache;
        _auditLog = auditLog;
        _logger = logger;
        var names = configuration.GetSection("Rbac:BootstrapAdmins").Get<string[]>() ?? Array.Empty<string>();
        _bootstrapAdmins = new HashSet<string>(names, StringComparer.OrdinalIgnoreCase);
    }

    private static (string Company, string Division, string Department) GetScope(ClaimsPrincipal user) =>
        (user.FindFirstValue("companyId") ?? "",
         user.FindFirstValue("divisionId") ?? "",
         user.FindFirstValue("departmentId") ?? "");

    private static string CacheKey(string c, string d, string dep, string e)
        => $"rbac:user:{c}|{d}|{dep}|{e}";

    private static IReadOnlyList<string> GetAllMappedColumns()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in PermissionColumnMap.Map.Values)
            foreach (var c in v) set.Add(c);
        foreach (var c in PermissionColumnMap.AllAccessFlags) set.Add(c);
        return set.ToList();
    }

    private static HashSet<string> MapColumnsToKeys(IReadOnlyDictionary<string, bool> columns)
    {
        foreach (var flag in PermissionColumnMap.AllAccessFlags)
            if (columns.TryGetValue(flag, out var v) && v)
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Permissions.All };

        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in PermissionColumnMap.Map)
            if (kvp.Value.Any(col => columns.TryGetValue(col, out var v) && v))
                keys.Add(kvp.Key);
        return keys;
    }

    public Task<string> GetEmployeeIdAsync(ClaimsPrincipal user, CancellationToken ct = default)
        => Task.FromResult(user.FindFirstValue("username") ?? string.Empty);

    public async Task<IReadOnlySet<string>> GetUserPermissionsAsync(
        ClaimsPrincipal user, CancellationToken ct = default)
    {
        try
        {
            var username = user.FindFirstValue("username");
            if (string.IsNullOrWhiteSpace(username))
                return new HashSet<string>();

            if (_bootstrapAdmins.Contains(username) ||
                _bootstrapAdmins.Contains($"{user.FindFirstValue("companyId")}:{username}"))
            {
                _logger.LogInformation("Bootstrap admin {Username} granted full permissions.", username);
                return new HashSet<string> { Permissions.All };
            }

            var (c, d, dep) = GetScope(user);
            var key = CacheKey(c, d, dep, username);

            if (!_cache.TryGetValue<IReadOnlySet<string>>(key, out var legacy) || legacy is null)
            {
                var columns = await _repository.GetAccessColumnsForUserAsync(
                    c, d, dep, username, GetAllMappedColumns(), ct);

                legacy = columns is null
                    ? new HashSet<string>()
                    : MapColumnsToKeys(columns);

                _cache.Set(key, legacy, CacheDuration);
            }

            // Effective access = legacy AccessPermissions flags + assigned roles.
            // Role permissions are not cached so that changes apply immediately.
            var set = new HashSet<string>(legacy, StringComparer.OrdinalIgnoreCase);

            try
            {
                set.UnionWith(await _roleRepository.GetActiveRolePermissionsAsync(c, username, ct));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not read role permissions for user {Username}.", username);
            }

            return set;
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid scope for user {Username}.", user.FindFirstValue("username"));
            return new HashSet<string>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving permissions for user {Username}.", user.FindFirstValue("username"));
            return new HashSet<string>();
        }
    }

    public async Task<IReadOnlyList<AccessUserSummary>> GetUsersAsync(
        ClaimsPrincipal user, CancellationToken ct = default)
    {
        var (c, d, dep) = GetScope(user);

        var users = await _repository.ListUsersInScopeAsync(c, d, dep, ct);
        if (users.Count == 0)
            return new List<AccessUserSummary>();

        var usernames = users.Select(u => u.Username).ToList();
        var accessByUser = await _repository.GetAccessColumnsForUsersAsync(
            c, d, dep, usernames, GetAllMappedColumns(), ct);

        var result = new List<AccessUserSummary>();

        foreach (var u in users)
        {
            var name = string.Join(" ",
                new[] { u.FirstName, u.LastName }
                    .Where(s => !string.IsNullOrWhiteSpace(s))).Trim();
            if (name.Length == 0) name = u.Username;

            if (accessByUser.TryGetValue(u.Username, out var cols))
            {
                var keys = MapColumnsToKeys(cols);
                var display = keys.Contains(Permissions.All)
                    ? Permissions.Catalog.Select(p => p.Key).ToList()
                    : keys.ToList();

                result.Add(new AccessUserSummary
                {
                    EmployeeId = u.Username,
                    Name = name,
                    HasRecord = true,
                    Permissions = display
                });
            }
            else
            {
                result.Add(new AccessUserSummary
                {
                    EmployeeId = u.Username,
                    Name = name,
                    HasRecord = false,
                    Permissions = new List<string>()
                });
            }
        }

        return result;
    }

    public async Task<bool> SaveUserAsync(
        ClaimsPrincipal user,
        string employeeId,
        IEnumerable<string> grantedKeys,
        CancellationToken ct = default)
    {
        try
        {
            var (c, d, dep) = GetScope(user);
            if (string.IsNullOrWhiteSpace(c) || string.IsNullOrWhiteSpace(employeeId))
            {
                _logger.LogWarning("Invalid scope or employee ID for permission update from user {Username}.",
                    user.FindFirstValue("username"));
                return false;
            }

            var exists = await _repository.UserExistsAsync(c, d, dep, employeeId, ct);
            if (!exists)
            {
                _logger.LogWarning("Employee {EmployeeId} not found in scope for user {Username}.",
                    employeeId, user.FindFirstValue("username"));
                return false;
            }

            await _repository.EnsureAccessRowAsync(c, d, dep, employeeId, ct);

            var granted = new HashSet<string>(
                grantedKeys ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);

            var allFlags = new HashSet<string>(
                PermissionColumnMap.AllAccessFlags, StringComparer.OrdinalIgnoreCase);

            var columnValues = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

            foreach (var kvp in PermissionColumnMap.Map)
            {
                var value = granted.Contains(kvp.Key);
                foreach (var col in kvp.Value)
                {
                    if (allFlags.Contains(col)) continue;
                    columnValues[col] = value || columnValues.GetValueOrDefault(col);
                }
            }

            await _repository.UpdateAccessColumnsAsync(c, d, dep, employeeId, columnValues, ct);

            // Log the permission change
            await _auditLog.LogPermissionChangeAsync(
                user,
                c,
                employeeId,
                "UpdatePermissions",
                newState: string.Join(", ", granted),
                ct: ct);

            // Invalidate cache for this user
            _cache.Remove(CacheKey(c, d, dep, employeeId));

            _logger.LogInformation("Permissions updated for employee {EmployeeId} by user {ActorId}. Granted: {Permissions}",
                employeeId, user.FindFirstValue("username"), string.Join(", ", granted));

            return true;
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Validation error while saving permissions for employee {EmployeeId}.", employeeId);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving permissions for employee {EmployeeId}.", employeeId);
            return false;
        }
    }
}