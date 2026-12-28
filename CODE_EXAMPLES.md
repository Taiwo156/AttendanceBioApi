# Code Examples & Key Patterns

## 1. Input Validation Pattern

**Before:**
```csharp
public async Task<bool> UserExistsAsync(string companyId, ...)
{
	// No validation
	using var connection = _factory.Create();
	// ... query
}
```

**After:**
```csharp
public async Task<bool> UserExistsAsync(string companyId, ...)
{
	if (string.IsNullOrWhiteSpace(companyId))
		throw new ArgumentException("Company ID cannot be null or empty.", nameof(companyId));

	if (string.IsNullOrWhiteSpace(username))
		throw new ArgumentException("Username cannot be null or empty.", nameof(username));

	using var connection = _factory.Create();
	// ... query
}
```

## 2. SQL Injection Prevention

**ColumnNameValidator Pattern:**
```csharp
// Safe column name validation using regex
var columnName = "EMView"; // User input
if (!ColumnNameValidator.IsSafeColumnName(columnName))
	throw new ArgumentException($"Invalid column name: {columnName}");

// Safe to use in string interpolation because validated
var sql = $"SELECT [{columnName}] FROM dbo.AccessPermissions";
```

## 3. Error Handling with Logging

**Before:**
```csharp
public async Task<bool> SaveUserAsync(ClaimsPrincipal user, string employeeId, ...)
{
	var exists = await _repository.UserExistsAsync(...);
	if (!exists) return false; // Silent failure

	await _repository.UpdateAccessColumnsAsync(...);
	return true;
}
```

**After:**
```csharp
public async Task<bool> SaveUserAsync(ClaimsPrincipal user, string employeeId, ...)
{
	try
	{
		var exists = await _repository.UserExistsAsync(...);
		if (!exists)
		{
			_logger.LogWarning("Employee {EmployeeId} not found for user {Username}.",
				employeeId, user.FindFirstValue("username"));
			return false;
		}

		// ... update permission

		_logger.LogInformation("Permissions updated for {EmployeeId} by {ActorId}.",
			employeeId, user.FindFirstValue("username"));

		return true;
	}
	catch (ArgumentException ex)
	{
		_logger.LogWarning(ex, "Validation error for employee {EmployeeId}.", employeeId);
		return false;
	}
	catch (Exception ex)
	{
		_logger.LogError(ex, "Error saving permissions for {EmployeeId}.", employeeId);
		return false;
	}
}
```

## 4. Audit Logging Integration

**Permission Change Audit:**
```csharp
// In PermissionService.SaveUserAsync
await _auditLog.LogPermissionChangeAsync(
	actor: user,                              // The person making the change
	companyId: c,                             // Company context
	targetEmployeeId: employeeId,             // Who is being modified
	operation: "UpdatePermissions",           // What action
	newState: string.Join(", ", granted),     // New permission set
	ct: ct);

// In AuditLogService, this creates an entry:
// {
//   TimestampUtc: "2024-01-15T10:30:00Z",
//   ActorId: "admin@company.com",
//   ActorName: "Admin User",
//   ResourceId: "EMP001",
//   Action: "UpdatePermissions",
//   ResourceType: "Permission",
//   NewState: "EmployeesView, EmployeesManage",
//   Status: "Success"
// }
```

## 5. API Layer Validation

**Enhanced Controller with Validation:**
```csharp
[HttpPut("users/{employeeId}")]
[HasPermission(Permissions.RolesManage)]
public async Task<IActionResult> Save(
	string employeeId,
	[FromBody] SaveAccessRequest request,
	CancellationToken ct)
{
	// Validate employeeId
	if (string.IsNullOrWhiteSpace(employeeId))
		return BadRequest(new StatusMessage<object>
		{
			Status = "Failed",
			Code = "400",
			Message = "Employee ID cannot be empty.",
			Data = null
		});

	// Validate model state (checks SaveAccessRequest attributes)
	if (!ModelState.IsValid)
	{
		var errors = ModelState.Values.SelectMany(v => v.Errors)
			.Select(e => e.ErrorMessage)
			.ToList();

		return BadRequest(new StatusMessage<object>
		{
			Status = "Failed",
			Code = "400",
			Message = "Invalid request: " + string.Join(", ", errors),
			Data = null
		});
	}

	var currentEmployeeId = await _permissions.GetEmployeeIdAsync(User, ct);

	// Validate actor has identity
	if (string.IsNullOrWhiteSpace(currentEmployeeId))
		return Unauthorized(new StatusMessage<object>
		{
			Status = "Failed",
			Code = "401",
			Message = "User identity not properly established.",
			Data = null
		});

	// Prevent privilege escalation
	if (string.Equals(currentEmployeeId, employeeId, StringComparison.OrdinalIgnoreCase)
		&& !requested.Contains(Permissions.RolesManage, StringComparer.OrdinalIgnoreCase))
	{
		_logger.LogWarning("User {UserId} attempted privilege escalation.", currentEmployeeId);
		return BadRequest(new StatusMessage<object>
		{
			Status = "Failed",
			Code = "400",
			Message = "You cannot remove your own access control permission.",
			Data = null
		});
	}

	// ... rest of implementation
}
```

## 6. Caching Pattern

```csharp
// Cache key includes full scope
private static string CacheKey(string companyId, string divisionId, 
	string departmentId, string employeeId)
	=> $"rbac:user:{companyId}|{divisionId}|{departmentId}|{employeeId}";

// Try to get from cache
if (_cache.TryGetValue<IReadOnlySet<string>>(key, out var cached) && cached is not null)
	return cached; // Cache hit - no DB call

// Cache miss - fetch from database
var permissions = await _repository.GetPermissionsAsync(...);

// Store in cache with TTL
_cache.Set(key, permissions, CacheDuration);

// Invalidate after change
_cache.Remove(cacheKey);
```

## 7. Data Model Validation

**Before:**
```csharp
public class SaveAccessRequest
{
	public List<string> Permissions { get; set; } = new();
}
// No validation - can be null, empty, or contain duplicates
```

**After:**
```csharp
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
```

## 8. Audit Trail Queries

**Get Permission History for Compliance:**
```csharp
// In controller or service
var history = await _auditLog.GetEmployeePermissionHistoryAsync(
	companyId: "COMP001",
	employeeId: "EMP001",
	days: 30);

// Returns all permission changes for past 30 days
foreach (var entry in history)
{
	Console.WriteLine($"{entry.TimestampUtc:yyyy-MM-dd HH:mm:ss} - " +
		$"{entry.ActorName} modified {entry.ResourceId}: " +
		$"{entry.PreviousState} → {entry.NewState}");
}
```

## 9. Exception Handling with Specific Messages

```csharp
try
{
	// Operation
}
catch (ArgumentException ex)
{
	// Input validation failed - client error
	return BadRequest(new StatusMessage<object>
	{
		Status = "Failed",
		Code = "400",
		Message = ex.Message, // "Company ID cannot be null or empty."
		Data = null
	});
}
catch (InvalidOperationException ex)
{
	// Business logic failed - client error
	return BadRequest(new StatusMessage<object>
	{
		Status = "Failed",
		Code = "400",
		Message = "Cannot grant permissions outside your scope.",
		Data = null
	});
}
catch (Exception ex)
{
	// Unexpected error - server error
	_logger.LogError(ex, "Unexpected error during permission operation.");
	return StatusCode(500, new StatusMessage<object>
	{
		Status = "Failed",
		Code = "500",
		Message = "An unexpected error occurred.",
		Data = null
	});
}
```

## 10. Security Pattern: Scope Boundary Validation

```csharp
// Define scope
var (companyId, divisionId, departmentId) = GetScope(user);

// Validate scope is complete
if (string.IsNullOrWhiteSpace(companyId))
{
	_logger.LogWarning("User attempted operation without valid company scope.");
	return Unauthorized("User scope not established.");
}

// Use scope for data access - ensures data isolation
var userList = await _repository.ListUsersInScopeAsync(
	companyId, divisionId, departmentId, ct);

// User can only access employees within their scope
var permissions = await _repository.GetAccessColumnsForUsersAsync(
	companyId, divisionId, departmentId, 
	usernames, columns, ct);
```

## Best Practices Applied

✅ **Defense in Depth**: Multiple validation layers
✅ **Fail Secure**: Defaults to deny/empty on error
✅ **Principle of Least Privilege**: Scope-based access control
✅ **Separation of Concerns**: Distinct layers (API → Service → Data)
✅ **Audit Trail**: All changes logged
✅ **Error Handling**: Graceful degradation with logging
✅ **Performance**: Caching with proper invalidation
✅ **Input Validation**: At multiple entry points
✅ **SQL Injection Prevention**: Parameterized queries + pattern validation
✅ **Logging**: Structured logging for debugging and security

---

## Common Scenarios

### Scenario 1: User Requests Their Permissions
```
1. GET /api/access/my-permissions
2. API extracts username from claims
3. Service checks cache (5-min TTL)
4. If miss: Query database for user's access columns
5. Map database columns to permission keys
6. Return permission set to client
7. Log cache hit/miss for monitoring
```

### Scenario 2: Admin Grants Permission
```
1. PUT /api/access/users/EMP001
2. API validates: employeeId, request model, actor identity
3. API prevents privilege escalation if self-modify without RolesManage
4. Service validates scope: actor and target in same company
5. Service queries database: employee exists in scope?
6. Service ensures row in AccessPermissions table
7. Service maps permission keys → database columns
8. repository updates all relevant columns
9. Service logs audit trail
10. Service invalidates cache for that user
11. Return success response
```

### Scenario 3: Audit & Compliance Query
```
1. Admin queries: "What permissions changed for employee X last month?"
2. Query: GetEmployeePermissionHistoryAsync(companyId, employeeId, days=30)
3. Database returns all AuditLog entries for ResourceId = employeeId
4. Admin reviews: Who changed what, when, by whom
5. Can trace privilege escalation attempts
6. Can verify compliance requirements
```
