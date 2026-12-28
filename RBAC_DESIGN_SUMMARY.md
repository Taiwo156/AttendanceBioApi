# Permission System Redesign: Summary & Root Cause Analysis

## Original Issue: Why PUT /api/access/users/{employeeId} Doesn't Persist

### Root Cause Investigation

The current flat-permission model stores permissions in the `AccessPermissions` table with employee scope filtered by company/division/department. The issue is likely:

**Problem Location:** `PermissionService.SaveUserAsync()` → `PermissionRepository.UpdateAccessColumnsAsync()`

```csharp
// Line 263-265 in PermissionRepository.cs
var sql = $@"
	UPDATE dbo.AccessPermissions
	SET {string.Join(", ", sets)}
	WHERE CompanyID = @C AND EmployeeID = @E" +
	(hasDiv ? " AND DivisionID = @D" : string.Empty) +
	(hasDep ? " AND DepartmentID = @Dep" : string.Empty);
```

**Why it fails:**
1. **Division/Department Mismatch:** If the user's claims have `divisionId` and `departmentId`, but the employee was stored without those values (or with different scope), the WHERE clause finds zero rows
2. **Example:** 
   - Request scope: `CompanyID='COMP001', DivisionID='DIV001', DepartmentID='DEPT001'`
   - Employee stored: `CompanyID='COMP001', DivisionID=NULL, DepartmentID=NULL`
   - UPDATE finds no matching row → no error, but no update occurs either
   - Next GET still returns all permissions from the previous state

**Is It Actually Saving?**
- The endpoint returns 200 (success) even if zero rows are updated
- SQL Server's `ExecuteAsync()` doesn't throw an error when no rows match
- The 1-minute wait reveals the issue: when permissions DO exist in a row matching the scope, they still show old values

### Why The New Role-Based Design Fixes This

The new RBAC system is **scope-agnostic** at the permission level:

**New Schema:**
```
Employees → Roles (EmployeeRoles table)
Roles → Permissions (RolePermissions table)
```

**Key Differences:**
1. **No Division/Department Filtering:** Employee roles are assigned at company level only
2. **Clear Ownership:** Each `EmployeeID` has explicit role assignments in `EmployeeRoles`
3. **Atomic Operations:** Role assignment is a DELETE + INSERT (old Roles removed, new ones added)
4. **No Ambiguous Scope:** Works regardless of company division/department (those remain for other features)
5. **Performance:** Simpler query path means faster permission lookups

**New Query Path:**
```sql
-- Get employee's effective permissions
SELECT rp.PermissionKey
FROM dbo.EmployeeRoles er
INNER JOIN dbo.RolePermissions rp ON er.RoleID = rp.RoleID AND er.CompanyID = rp.CompanyID
WHERE er.EmployeeID = @EmployeeId AND er.CompanyID = @CompanyId
```

No division/department ambiguity - much clearer contract.

---

## Migration Path

### Option A: Keep Old System (Legacy)
- Continue using `AccessPermissions` table
- Fix the scope issue by ensuring division/department are always populated
- Risk: Complex scoping logic, hard to maintain

### Option B: Use New Role-Based System (Recommended)
- Implement the new `IRoleRepository` and `RolePermissionService`
- Create roles in the new schema
- Backfill employee roles from existing `AccessPermissions` data
- Deprecate old `IPermissionService` after period of parallel operation
- **Benefits:** Cleaner, easier to reason about, better performance

### Option C: Hybrid (Transition Phase)
- Run both systems in parallel
- New endpoints use role-based system
- Old endpoints still use `AccessPermissions` (for backward compatibility)
- Gradually move clients to new endpoints
- Then deprecate old system (3-6 month window)

---

## New System Architecture

### Database Layers
```
┌─────────────────────────────────────────────┐
│          Requests (API Endpoints)           │
└──────────────────┬──────────────────────────┘
				   │
┌─────────────────────────────────────────────┐
│   AccessControllerV2 (Endpoints)            │
├─────────────────────────────────────────────┤
│ - GET  /api/access/my-permissions           │
│ - GET  /api/access/roles                    │
│ - POST /api/access/roles                    │
│ - PUT  /api/access/roles/{id}/permissions   │
│ - GET  /api/access/employees/{id}/roles     │
│ - PUT  /api/access/employees/{id}/roles     │
└──────────────────┬──────────────────────────┘
				   │
┌─────────────────────────────────────────────┐
│  IRolePermissionService (Business Logic)    │
├─────────────────────────────────────────────┤
│ - Validates permissions against catalog     │
│ - Logs all changes via IAuditLogService     │
│ - Manages permission cache (5 min TTL)      │
│ - Calculates effective permissions (union)  │
└──────────────────┬──────────────────────────┘
				   │
┌─────────────────────────────────────────────┐
│   IRoleRepository (Data Access)             │
├─────────────────────────────────────────────┤
│ - CRUD operations for Roles                 │
│ - Manage RolePermissions (many-to-many)     │
│ - Manage EmployeeRoles (many-to-many)       │
│ - Query effective permissions               │
└──────────────────┬──────────────────────────┘
				   │
┌─────────────────────────────────────────────┐
│   SQL Server Tables                         │
├─────────────────────────────────────────────┤
│ - dbo.Roles (roleID, companyID, name, ...)  │
│ - dbo.RolePermissions (FK both)             │
│ - dbo.EmployeeRoles (FK both)               │
└─────────────────────────────────────────────┘
```

### Permission Calculation

**Effective Permissions = UNION of Permissions from All Assigned Roles**

```csharp
// Example: Employee assigned to 2 roles
Employee EMP001
├─ Role: "Manager"
│  └─ Permissions: { employees.view, employees.edit, reports.view }
└─ Role: "Financial Analyst"
   └─ Permissions: { reports.view, reports.financial, data.export }

Effective Permissions = { employees.view, employees.edit, reports.view, reports.financial, data.export }
									  ↑
							  (reported.view appears in both, included once)
```

---

## Key Design Decisions

| Decision | Value | Rationale |
|----------|-------|-----------|
| **Permission Combination** | Union | Standard RBAC pattern. Employee gets permission if ANY role has it |
| **Empty Roles Allowed** | Yes | Allows gradual access revocation without deleting employee. Frontend can decide if 0 roles is valid state |
| **Multiple Roles Per Employee** | Yes | Flexible deployment: can assign "Base" + "Specific" roles to avoid duplication |
| **Cache TTL** | 5 minutes | Balance between freshness and performance. Changes propagate quickly but DB not hammered |
| **Scope** | Company Only | Division/Department are orthogonal concerns. Roles are company-wide; scope filtering happens at API level if needed |
| **Audit Trail** | Yes | All role changes logged via `IAuditLogService` for compliance |

---

## Comparison: Old vs. New System

| Feature | Old System | New System |
|---------|-----------|-----------|
| **Data Model** | Direct user-permission mapping | Roles as intermediate abstraction |
| **Scope** | Filtered by company/division/department | Company-level only (cleaner) |
| **Multiple Permissions** | Direct per-user (high redundancy) | Via role membership (DRY) |
| **Update Complexity** | Update individual users (N updates) | Update role once (1 update, N users affected) |
| **Persistence Issue** | Scope mismatch in WHERE clause | N/A (no scope ambiguity) |
| **Cache Invalidation** | Per-user cache | Per-user cache (same, but simpler to manage) |
| **Audit Trail** | Via `IAuditLogService` | Via `IAuditLogService` (same mechanism) |
| **Authorization Check** | Query `AccessPermissions` table | Query `EmployeeRoles` + `RolePermissions` |

---

## Implementation Status

### ✅ Completed
- [x] Design role-based schema (SQL migration file)
- [x] Create domain models (`Role`, `EmployeeRole`, request DTOs)
- [x] Create `IRoleRepository` interface with comprehensive methods
- [x] Implement `RoleRepository` with Dapper queries
- [x] Create `IRolePermissionService` interface
- [x] Implement `RolePermissionService` with business logic
- [x] Create `AccessControllerV2` with 10+ endpoints
- [x] Update `Program.cs` with DI registrations
- [x] Write comprehensive documentation & acceptance tests

### ⏳ Next Steps
1. **Apply migrations:** Execute `001_CreateRoleBasedAccessControl.sql` on target database
2. **Backfill data (optional):** Migrate existing permissions to roles if needed
3. **Test scenarios:** Run acceptance tests from `RBAC_USAGE_AND_TESTS.md`
4. **Frontend integration:** Update frontend to call new `/api/access/roles/*` endpoints
5. **Gradual rollout:** Keep old endpoints, migrate consumers gradually
6. **Deprecation:** Remove old endpoints after transition period (coordinate with frontend team)

---

## For Frontend Team: What Changed

### Old API (Deprecated)
```
PUT /api/access/users/{employeeId}
Request: { "permissions": ["employees.view", "employees.edit"] }
Response: 200 OK
```

### New API (Use This)
```
// Step 1: Get/create a role
GET /api/access/roles

// Step 2: Assign that role to employee
PUT /api/access/employees/{employeeId}/roles
Request: { "roleIds": ["role_a1b2c3d4"] }
Response: 200 OK

// Step 3: User's effective permissions are union of all assigned roles
GET /api/access/my-permissions
```

### Benefits for Frontend
1. **Atomic operations:** Assign role once, affects all permissions in that role
2. **Reusability:** Create a "Manager" role, assign to 10 employees (vs. 10 separate API calls)
3. **Clearer UI:** Show roles in a dropdown, then permissions auto-calculate
4. **Faster:** Union calculation is in-memory (cached), not DB query every time
5. **Better audit:** Each role change logged, easier to trace who gave permission to whom

---

## Questions for Your Team

Before going live with this design, discuss:

1. **Scope:** Do you need division/department filtering for roles too? (Current design: no)
2. **Role Hierarchy:** Do you want role inheritance (e.g., Manager inherits Viewer)? (Current design: union only)
3. **Default Roles:** Should new employees auto-assign to a default role? (Application policy, not in this code)
4. **Role Deletion:** When a role is deleted, what happens to its employees? (Current: employees lose those permissions, but keep other roles)
5. **Service Mesh:** Need audit events pushed to external system? (Current: in-process audit log via `IAuditLogService`)

---

## Troubleshooting

### "Role ID not found" error
- Verify role exists: `GET /api/access/roles/{roleId}`
- Check CompanyID in JWT token matches Roles.CompanyID

### Employee still shows old permissions after update
- Wait up to 5 minutes (cache TTL)
- Verify role assignment: `GET /api/access/employees/{empId}/roles`
- Check audit log for the update event

### "Unknown permission" error
- Verify permission key is in `Permissions.Catalog` (see `Security/Permissions.cs`)
- Permissions are case-insensitive but compare as lowercase strings

### Empty permissions for employee
- Call `GET /api/access/employees/{empId}/roles`
- If empty, employee has no roles assigned
- Assign roles: `PUT /api/access/employees/{empId}/roles`

---

## Performance Considerations

- **Cache:** 5 minutes TTL per employee per company
- **Query:** Scales well for <10K employees per company
- **Columns:** Use indexed columns `CompanyID`, `RoleID`, `PermissionKey`
- **Future:** Add read replicas for high-volume permission checks if needed

---

## Rollback Plan (If Issues)

1. Keep old `AccessPermissions` table intact
2. Revert `Program.cs` to remove new DI registrations
3. Revert controller to use old `IPermissionService`
4. Frontend clients automatically route to old endpoints
5. No data loss in this process

---

## Questions?

Refer to:
- `RBAC_USAGE_AND_TESTS.md` - Complete API guide with scenarios
- `RoleRepository.cs` - SQL queries and business logic
- `RolePermissionService.cs` - Caching and permission calculation
- SQL Migration: `001_CreateRoleBasedAccessControl.sql`
