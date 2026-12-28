# Quick Implementation & Deployment Guide

## Files Changed/Added

### New Files Created (8 files)
1. `AttendanceBioAPI.Data\Security\ColumnNameValidator.cs` - SQL injection prevention validator
2. `AttendanceBioAPI.Data\Models\AuditLog.cs` - Audit log domain model
3. `AttendanceBioAPI.Data\Interfaces\IAuditLogRepository.cs` - Audit repository interface
4. `AttendanceBioAPI.Data\Repo\AuditLogRepository.cs` - Audit repository implementation
5. `AttendanceBioAPI.Service\Interfaces\IAuditLogService.cs` - Audit service interface
6. `AttendanceBioAPI.Service\AuditLogService.cs` - Audit service implementation

### Files Modified (4 files)
1. `AttendanceBioAPI.Data\Repo\PermissionRepository.cs` - Added input validation
2. `AttendanceBioAPI.Data\Models\Request\SaveAccessRequest.cs` - Added validation attributes
3. `AttendanceBioAPI\Controllers\AccessController.cs` - Enhanced error handling & logging
4. `AttendanceBioAPI.Service\PermissionService.cs` - Added logging & error handling

## Step-by-Step Deployment

### Step 1: Database Migrations
Create the audit logs table:

```sql
CREATE TABLE dbo.AuditLogs (
	Id BIGINT PRIMARY KEY IDENTITY(1,1),
	TimestampUtc DATETIME2 NOT NULL DEFAULT GETUTCDATE(),
	CompanyID NVARCHAR(50) NOT NULL,
	ActorID NVARCHAR(50) NOT NULL,
	ActorName NVARCHAR(255),
	ResourceID NVARCHAR(255) NOT NULL,
	Action NVARCHAR(100) NOT NULL,
	ResourceType NVARCHAR(100) DEFAULT 'Permission',
	PreviousState NVARCHAR(MAX),
	NewState NVARCHAR(MAX),
	IpAddress NVARCHAR(45),
	HttpMethod NVARCHAR(10),
	Endpoint NVARCHAR(500),
	Status NVARCHAR(50) DEFAULT 'Success',
	ErrorMessage NVARCHAR(MAX),
	Notes NVARCHAR(MAX),

	INDEX IX_AuditLogs_CompanyId ON CompanyID,
	INDEX IX_AuditLogs_ActorId ON ActorID,
	INDEX IX_AuditLogs_ResourceId ON ResourceID,
	INDEX IX_AuditLogs_Timestamp ON TimestampUtc DESC
);
```

### Step 2: Dependency Injection Configuration

Update your Startup.cs or Program.cs:

```csharp
// Add this to your services configuration
services.AddScoped<IPermissionRepository, PermissionRepository>();
services.AddScoped<IAuditLogRepository, AuditLogRepository>();
services.AddScoped<IPermissionService, PermissionService>();
services.AddScoped<IAuditLogService, AuditLogService>();
services.AddMemoryCache();
services.AddLogging();
```

### Step 3: Configuration Updates

Add to appsettings.json:

```json
{
  "Rbac": {
	"BootstrapAdmins": [
	  "admin@company.com",
	  "super-admin"
	]
  },
  "Logging": {
	"LogLevel": {
	  "AttendanceBioAPI.Service.PermissionService": "Information",
	  "AttendanceBioAPI.Data.Repo.PermissionRepository": "Warning"
	}
  }
}
```

### Step 4: Build & Test

```powershell
# Build solution
dotnet build

# Run tests
dotnet test

# Publish
dotnet publish -c Release
```

### Step 5: Deploy

1. Backup existing database
2. Run migration script (Step 1)
3. Deploy application
4. Monitor logs for any issues
5. Test permission assignment workflows

## Verification Checklist

- [ ] Solution builds with no errors
- [ ] All unit tests pass
- [ ] Database migration successful
- [ ] Application starts without errors
- [ ] Audit logs table is created
- [ ] Permission endpoints return expected responses
- [ ] Audit logs are being written
- [ ] Error logging is working correctly
- [ ] Invalid inputs are properly rejected
- [ ] Privilege escalation is prevented

## Rollback Plan

If issues occur:

1. Revert to previous application version
2. Keep audit logs table (safe to leave)
3. Check logs for specific error messages
4. Contact support with error details

## Monitoring & Maintenance

### Key Metrics to Monitor
- Permission grant/revoke operations (audit logs)
- Failed permission attempts
- Database query performance
- Cache hit rate

### Audit Log Cleanup (Optional - Run Monthly)
```sql
-- Archive old audit logs (keep 90 days)
DELETE FROM dbo.AuditLogs 
WHERE TimestampUtc < DATEADD(DAY, -90, GETUTCDATE())
  AND [Status] = 'Success';
```

### Cache Invalidation (If Needed)
In C#:
```csharp
private readonly IMemoryCache _cache;

// Clear all permission caches
_cache.Remove(CacheKey(companyId, divisionId, departmentId, employeeId));
```

## Support & Testing

### Manual Test Cases

1. **Grant Permission**
   - PUT /api/access/users/{employeeId}
   - Body: `{ "permissions": ["EmployeesView"] }`
   - Verify: Audit log created, cache cleared

2. **View Permissions**
   - GET /api/access/my-permissions
   - Verify: Returns correct permission set

3. **Invalid Input**
   - PUT /api/access/users/{invalidId}
   - Verify: Returns 400 with error message

4. **Privilege Escalation Prevention**
   - User tries to remove RolesManage from themselves
   - Verify: Returns 400 with prevention message

## Performance Tuning

If needed, adjust cache duration in PermissionService.cs:
```csharp
private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5); // Adjust here
```

## Security Hardening Summary

| Layer | Protection |
|-------|-----------|
| API | Input validation, model state checking, security logging |
| Service | Scope boundary validation, error handling, cache management |
| Data | Parameterized queries, SQL injection prevention, audit trail |
| Database | Multi-layered indexes for audit queries, audit trail persistence |

---

**Next Steps:**
1. Review all code changes
2. Run your test suite
3. Deploy to staging environment
4. Test thoroughly
5. Deploy to production
6. Monitor audit logs and system performance
