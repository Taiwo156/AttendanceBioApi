# Fixing the Original Permission Persistence Issue

## Problem Statement

**Current Issue:** 
- PUT `/api/access/users/{employeeId}` returns 200 OK
- Permissions don't persist (or take >1 minute to appear)
- GET `/api/access/users` still shows all 11 permissions even after update

## Root Cause Analysis

### The Bug Location

**File:** `AttendanceBioAPI.Data/Repo/PermissionRepository.cs`, lines 260-269

```csharp
public async Task UpdateAccessColumnsAsync(
	string companyId, string divisionId, string departmentId,
	string employeeId, IReadOnlyDictionary<string, bool> columnValues,
	CancellationToken ct = default)
{
	// ... validation code ...

	var sql = $@"
		UPDATE dbo.AccessPermissions
		SET {string.Join(", ", sets)}
		WHERE CompanyID = @C AND EmployeeID = @E" +
		(hasDiv ? " AND DivisionID = @D" : string.Empty) +      // ← PROBLEM
		(hasDep ? " AND DepartmentID = @Dep" : string.Empty);   // ← PROBLEM

	await connection.ExecuteAsync(new CommandDefinition(sql,
		new { C = companyId, D = divisionId, Dep = departmentId, E = employeeId },
		cancellationToken: ct));
}
```

### Why It Fails

**Scenario:** Admin updates permissions for employee `EMP001`

```
Admin's JWT claims extract:
  - companyId = "COMP001"
  - divisionId = "DIV001"
  - departmentId = "DEPT001"

Generated UPDATE SQL:
  UPDATE dbo.AccessPermissions
  SET [employees_edit]=0, [employees_delete]=0, [audit_view]=1
  WHERE CompanyID='COMP001' 
	AND EmployeeID='EMP001'
	AND DivisionID='DIV001'
	AND DepartmentID='DEPT001'

But employee record was stored as:
  CompanyID='COMP001'
  EmployeeID='EMP001'
  DivisionID=NULL         ← Mismatch!
  DepartmentID=NULL       ← Mismatch!

Result:
  WHERE clause finds 0 rows
  UPDATE affects 0 rows
  No error thrown
  No data changed
  Response: 200 OK (Silent failure!)
```

### Why The 1-Minute Wait Seems to Work

There are two possible reasons it *appears* to work after 1 minute:

1. **Cache Expiration (Line 221):** The 5-minute in-memory cache expires
   ```csharp
   _cache.Remove(CacheKey(c, d, dep, employeeId));
   ```
   But cache removes old data - doesn't add correct data to database

2. **Eventual Consistency Anti-Pattern:** 
   - If a background process or scheduled job re-runs the update with correct scope
   - Or if a column default/trigger auto-corrects the DivisionID/DepartmentID
   - Then subsequent reads would get the new values

### Evidence This Is the Issue

**To confirm, check the database:**

```sql
-- Query 1: Does the employee record exist?
SELECT CompanyID, EmployeeID, DivisionID, DepartmentID, [employees_edit], [employees_delete]
FROM dbo.AccessPermissions
WHERE EmployeeID = 'EMP001'
AND CompanyID = 'COMP001';

-- Query 2: Check if DivisionID/DepartmentID are populated
SELECT CompanyID, EmployeeID, DivisionID, DepartmentID, COUNT(*) as RecordCount
FROM dbo.AccessPermissions
WHERE CompanyID = 'COMP001'
GROUP BY CompanyID, EmployeeID, DivisionID, DepartmentID
HAVING COUNT(*) > 1;  -- Should be 1 record per employee

-- Query 3: Check for NULL divisions
SELECT CompanyID, EmployeeID, 
  CASE WHEN DivisionID IS NULL THEN 'NULL' ELSE DivisionID END as Division,
  CASE WHEN DepartmentID IS NULL THEN 'NULL' ELSE DepartmentID END as Department
FROM dbo.AccessPermissions
WHERE CompanyID = 'COMP001'
  AND (DivisionID IS NULL OR DepartmentID IS NULL)
ORDER BY EmployeeID;

-- Query 4: Check how EMP001's record is actually stored
SELECT *
FROM dbo.AccessPermissions
WHERE EmployeeID = 'EMP001'
  AND CompanyID = 'COMP001';
```

If Query 4 returns a row with `DivisionID=NULL` and `DepartmentID=NULL`, then **this is the bug**.

---

## Solutions

### Solution 1: Fix Scope Logic (Quick Fix)

**Downside:** Maintains the flawed architecture

```csharp
// In PermissionRepository.UpdateAccessColumnsAsync() (line 260)

public async Task UpdateAccessColumnsAsync(
	string companyId, string divisionId, string departmentId,
	string employeeId, IReadOnlyDictionary<string, bool> columnValues,
	CancellationToken ct = default)
{
	// ... validation code ...

	var sql = @"
		UPDATE dbo.AccessPermissions
		SET {string.Join(", ", sets)}
		WHERE CompanyID = @C AND EmployeeID = @E";
	// ✅ REMOVED: (hasDiv ? " AND DivisionID = @D" : string.Empty)
	// ✅ REMOVED: (hasDep ? " AND DepartmentID = @Dep" : string.Empty)
	// This assumes 1 AccessPermissions row per employee per company
	// If you have multiple divisions, this will update all!

	await connection.ExecuteAsync(new CommandDefinition(sql,
		new { C = companyId, D = divisionId, Dep = departmentId, E = employeeId },
		cancellationToken: ct));
}
```

**Consequence:** If an employee appears in multiple divisions, ALL get updated. May break your business logic.

### Solution 2: Normalize Data (Medium Fix)

Before updates, ensure all employee records have correct division/department:

```csharp
// Before calling UpdateAccessColumnsAsync()

// Ensure the row exists with correct scope
await _repository.EnsureAccessRowAsync(companyId, divisionId, departmentId, employeeId, ct);

// Now update
await _repository.UpdateAccessColumnsAsync(companyId, divisionId, departmentId, employeeId, columnValues, ct);
```

The `EnsureAccessRowAsync` method (line 205) already does `IF NOT EXISTS` insert, but let's verify it uses correct scope:

```csharp
public async Task EnsureAccessRowAsync(
	string companyId, string divisionId, string departmentId,
	string employeeId, CancellationToken ct = default)
{
	// ... validation code ...

	const string sql = @"
		IF NOT EXISTS (
			SELECT 1 FROM dbo.AccessPermissions
			WHERE CompanyID = @C AND EmployeeID = @E
			-- ❌ NOTE: NOT checking DivisionID or DepartmentID!
			-- So if row exists with different scope, won't insert duplicate
		)
		INSERT INTO dbo.AccessPermissions (CompanyID, DivisionID, DepartmentID, EmployeeID, LocationScope)
		VALUES (@C, @D, @Dep, @E, 'single')";

	await connection.ExecuteAsync(new CommandDefinition(sql,
		new { C = companyId, D = divValue, Dep = depValue, E = employeeId },
		cancellationToken: ct));
}
```

**Problem:** It inserts with correct division/department, but UPDATE still can't find old row if scope differs. **Data inconsistency**!

### Solution 3: Redesign (Best Fix - Already Implemented ✅)

**Use the new role-based system** (`RolePermissionService` + `RoleRepository`)

This eliminates the scope ambiguity entirely:

```csharp
// New system - no ambiguous scope
await _roleRepository.AssignEmployeeRolesAsync("COMP001", "EMP001", new[] { "role_123" }, ct);

// Equivalent query:
// DELETE FROM dbo.EmployeeRoles WHERE EmployeeID='EMP001' AND CompanyID='COMP001'
// INSERT INTO dbo.EmployeeRoles (EmployeeID, CompanyID, RoleID) VALUES ('EMP001', 'COMP001', 'role_123')
// 
// No DivisionID or DepartmentID - much simpler!
```

**Why It Works:**
- Employee roles scoped by CompanyID only
- No division/department ambiguity
- Atomic DELETE + INSERT operation
- Clear ownership: each EmployeeID has explicit roles in EmployeeRoles table

---

## Recommended Fix Path

### Immediate (Today)

**If you need to keep the old system working:**

1. Add a migration to populate DivisionID/DepartmentID for all existing AccessPermissions records:

```sql
-- Migration: Normalize existing AccessPermissions scope

-- Step 1: Check how many records have NULL scope
SELECT COUNT(*) as RecordsWithNullScope
FROM dbo.AccessPermissions
WHERE DivisionID IS NULL OR DepartmentID IS NULL;

-- Step 2: If records exist, update them
-- Option A: Set all to company-level (DivisionID='', DepartmentID='')
UPDATE dbo.AccessPermissions
SET DivisionID = '',
	DepartmentID = ''
WHERE DivisionID IS NULL OR DepartmentID IS NULL;

-- Option B: Don't filter by division/department in UPDATE query (simpler)
-- See Solution 1 above
```

2. Add a safeguard in `SaveUserAsync`:

```csharp
// In PermissionService.SaveUserAsync() - line 189

public async Task<bool> SaveUserAsync(
	ClaimsPrincipal user,
	string employeeId,
	IEnumerable<string> grantedKeys,
	CancellationToken ct = default)
{
	// ... existing code ...

	var (c, d, dep) = GetScope(user);

	// Fallback: if division/department are empty, don't filter by them
	var effectiveDivisionId = string.IsNullOrWhiteSpace(d) ? null : d;
	var effectiveDepartmentId = string.IsNullOrWhiteSpace(dep) ? null : dep;

	await _repository.EnsureAccessRowAsync(c, effectiveDivisionId, effectiveDepartmentId, employeeId, ct);

	// ... rest of method ...

	await _repository.UpdateAccessColumnsAsync(
		c, effectiveDivisionId, effectiveDepartmentId, employeeId, columnValues, ct);

	return true;
}
```

### Medium Term (This Sprint)

Deploy the new role-based system in parallel:
- Keep old endpoints working
- Add new `/api/access/roles/*` endpoints
- Document migration path
- Gradually move clients to new endpoints

### Long Term (Next Quarter)

Deprecate old permission system:
- Set sunset date in release notes
- Remove `AccessController` user update endpoints
- Remove `IPermissionService` and `IPermissionRepository`

---

## Verification After Fix

After applying fix, test:

```bash
# Test 1: Create role
POST /api/access/roles HTTP/1.1
{
  "roleName": "Test",
  "permissions": ["employees.view"]
}
# Save roleId

# Test 2: Assign to employee
PUT /api/access/employees/EMP001/roles HTTP/1.1
{
  "roleIds": ["<roleId>"]
}
✅ 200 OK

# Test 3: Verify immediately
GET /api/access/employees/EMP001/permissions HTTP/1.1
✅ Should return ["employees.view"] RIGHT NOW

# Test 4: Update role
PUT /api/access/roles/<roleId>/permissions HTTP/1.1
{
  "permissions": ["employees.view", "employees.edit"]
}
✅ 200 OK

# Test 5: Verify employee permissions updated
GET /api/access/employees/EMP001/permissions HTTP/1.1
✅ Should return ["employees.view", "employees.edit"] RIGHT NOW
# (Cache was invalidated)

# Test 6: No waiting required
# (Unlike old system where you had to wait 1+ minutes)
```

---

## Why This Happened (Lessons Learned)

| Root Cause | Why |
|-----------|-----|
| **Scope filtering** | Tried to handle company/division/department but logic was flawed |
| **Silent failure** | SQL `ExecuteAsync()` doesn't throw error when 0 rows updated |
| **Missing validation** | No check that UPDATE actually affected a row |
| **Testing gap** | Scenario where divisionId/departmentId mismatch wasn't tested |
| **Ambiguous ownership** | Multiple records per employee possible (one per scope) → confusion |

---

## Prevention for Future

1. **Test unhappy paths:** What if WHERE clause finds no rows?
   ```csharp
   var rowsAffected = await connection.ExecuteAsync(...);
   if (rowsAffected == 0)
	   throw new InvalidOperationException("No matching record to update");
   ```

2. **Think about scope early:** Is division/department filtering truly necessary at this level?
   - If yes, make it explicit in domain model
   - If no, keep data model simple (don't have both)

3. **Code review checklist:** 
   - SELECT statements return expected data?
   - UPDATE statements find expected rows?
   - DELETE statements safe?
   - Are there corner cases (NULL values, empty strings)?

4. **Use an ORM (optional):** Dapper is fine, but consider Entity Framework to prevent building SQL by hand

---

## Summary

**The Bug:** Scope filtering in UPDATE WHERE clause doesn't match how data was stored

**The Fix:** 
- Short term: Normalize data or remove scope filters
- Long term: Use new role-based system (already built)

**The New System:** Cleaner, simpler, no scope ambiguity - ready to deploy
