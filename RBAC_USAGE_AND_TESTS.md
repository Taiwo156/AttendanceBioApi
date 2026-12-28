# Role-Based Access Control (RBAC) - Acceptance Tests & Usage Guide

## Overview

The system has been redesigned to use **role-based access control** where:
- **Roles** are groups of permissions
- **Employees** are assigned one or more roles
- **Effective permissions** are the **union** of all permissions from assigned roles
- An employee with **zero roles** has **no permissions**
- Permissions are cached for 5 minutes for performance

## Key Endpoints

### 1. User Permissions
```
GET /api/access/my-permissions
```
Returns the authenticated user's effective permissions.

**Response:**
```json
{
  "status": "Success",
  "code": "200",
  "message": "Current user permissions retrieved.",
  "data": ["employees.view", "employees.edit", "reports.view"]
}
```

---

### 2. Role Management

#### Get All Roles
```
GET /api/access/roles?activeOnly=true
```
Requires: `roles.manage` permission

**Response:**
```json
{
  "status": "Success",
  "code": "200",
  "message": "2 roles retrieved.",
  "data": [
	{
	  "roleID": "role_a1b2c3d4e5f6",
	  "companyID": "COMP001",
	  "roleName": "Manager",
	  "description": "Managers can view and edit employee data",
	  "isActive": true,
	  "createdAt": "2024-01-15T10:30:00Z",
	  "updatedAt": "2024-01-20T14:45:00Z",
	  "permissions": ["employees.view", "employees.edit", "reports.view"]
	},
	{
	  "roleID": "role_x7y8z9a0b1c2",
	  "companyID": "COMP001",
	  "roleName": "Viewer",
	  "description": "Read-only access to reports",
	  "isActive": true,
	  "createdAt": "2024-01-10T09:00:00Z",
	  "updatedAt": "2024-01-10T09:00:00Z",
	  "permissions": ["reports.view"]
	}
  ]
}
```

#### Get Specific Role
```
GET /api/access/roles/{roleId}
```
Requires: `roles.manage` permission

---

#### Create Role
```
POST /api/access/roles
```
Requires: `roles.manage` permission

**Request:**
```json
{
  "roleName": "Financial Analyst",
  "description": "Access to financial reports and data",
  "permissions": ["reports.view", "reports.financial_view", "data.export"]
}
```

**Response:** (201 Created)
```json
{
  "status": "Success",
  "code": "201",
  "message": "Role created with ID role_m1n2o3p4q5r6.",
  "data": "role_m1n2o3p4q5r6"
}
```

#### Update Role Permissions
```
PUT /api/access/roles/{roleId}/permissions
```
Requires: `roles.manage` permission

**Request:**
```json
{
  "permissions": ["employees.view", "employees.edit", "employees.delete", "reports.view"]
}
```

Replaces ALL existing permissions for the role. Empty array removes all permissions.

---

### 3. Employee Role Assignment

#### Get Employee's Assigned Roles
```
GET /api/access/employees/{employeeId}/roles
```
Requires: `roles.manage` permission

**Response:**
```json
{
  "status": "Success",
  "code": "200",
  "message": "2 role(s) assigned to employee EMP001.",
  "data": [
	{
	  "roleID": "role_a1b2c3d4e5f6",
	  "roleName": "Manager",
	  "permissions": ["employees.view", "employees.edit", "reports.view"]
	},
	{
	  "roleID": "role_x7y8z9a0b1c2",
	  "roleName": "Financial Analyst",
	  "permissions": ["reports.financial_view", "data.export"]
	}
  ]
}
```

#### Get Employee's Effective Permissions
```
GET /api/access/employees/{employeeId}/permissions
```
Requires: `roles.manage` permission

**Response:**
```json
{
  "status": "Success",
  "code": "200",
  "message": "5 permission(s) for employee EMP001.",
  "data": ["employees.view", "employees.edit", "reports.view", "reports.financial_view", "data.export"]
}
```

#### Assign Roles to Employee
```
PUT /api/access/employees/{employeeId}/roles
```
Requires: `roles.manage` permission
Replaces ALL existing role assignments for the employee.

**Request:**
```json
{
  "roleIds": ["role_a1b2c3d4e5f6", "role_x7y8z9a0b1c2"]
}
```

**Response:**
```json
{
  "status": "Success",
  "code": "200",
  "message": "Employee EMP001 assigned to 2 role(s).",
  "data": null
}
```

**Note:** Sending an empty `roleIds` array will remove all roles from the employee:
```json
{
  "roleIds": []
}
```
Response:
```json
{
  "status": "Success",
  "code": "200",
  "message": "Employee EMP001 assigned to 0 role(s).",
  "data": null
}
```

---

## Acceptance Test Scenarios

### Scenario 1: Basic Role Creation and Assignment

**Test Steps:**

1. **Create "Manager" role with permissions:**
   ```
   POST /api/access/roles
   {
	 "roleName": "Manager",
	 "description": "Managers manage employee data",
	 "permissions": ["employees.view", "employees.edit", "reports.view"]
   }
   ```
   - Verify role is created with ID (e.g., `role_123`)
   - Verify GET /api/access/roles/{role_123} returns the 3 permissions

2. **Assign employee EMP001 to Manager role:**
   ```
   PUT /api/access/employees/EMP001/roles
   {
	 "roleIds": ["role_123"]
   }
   ```
   - Verify response is 200

3. **Verify effective permissions:**
   ```
   GET /api/access/employees/EMP001/permissions
   ```
   - Should return: `["employees.view", "employees.edit", "reports.view"]`

4. **Login as EMP001 and get permissions:**
   ```
   GET /api/access/my-permissions
   ```
   - Should return the same 3 permissions

5. **Verify authorization:**
   - Action requiring `employees.view` → ✅ Allowed
   - Action requiring `employees.delete` → ❌ Denied (403 Forbidden)

---

### Scenario 2: Multiple Roles Union (Primary Test)

**Test Steps:**

1. **Create "Viewer" role:**
   ```
   POST /api/access/roles
   {
	 "roleName": "Viewer",
	 "permissions": ["reports.view", "data.view"]
   }
   ```
   ID: `role_viewer`

2. **Create "Financial Analyst" role:**
   ```
   POST /api/access/roles
   {
	 "roleName": "Financial Analyst",
	 "permissions": ["reports.financial_view", "data.export"]
   }
   ```
   ID: `role_analyst`

3. **Assign both roles to employee EMP002:**
   ```
   PUT /api/access/employees/EMP002/roles
   {
	 "roleIds": ["role_viewer", "role_analyst"]
   }
   ```

4. **Verify union of permissions:**
   ```
   GET /api/access/employees/EMP002/permissions
   ```
   - Should return: `["reports.view", "data.view", "reports.financial_view", "data.export"]`
   - Verify no duplicates
   - Verify alphabetically sorted

5. **Verify employee can use all permissions:**
   - `reports.view` ✅
   - `data.view` ✅
   - `reports.financial_view` ✅
   - `data.export` ✅
   - `employees.edit` ❌

---

### Scenario 3: Role Permission Update & Cache Invalidation

**Test Steps:**

1. **Assign EMP003 to "Manager" role:**
   ```
   PUT /api/access/employees/EMP003/roles
   {
	 "roleIds": ["role_123"]  // Manager role with 3 permissions
   }
   ```

2. **Verify employee's initial permissions ( should be cached):**
   ```
   GET /api/access/employees/EMP003/permissions
   ```
   Returns: `["employees.view", "employees.edit", "reports.view"]`

3. **Update the Manager role's permissions:**
   ```
   PUT /api/access/roles/role_123/permissions
   {
	 "permissions": ["employees.view", "reports.view", "audit.view"]
   }
   ```
   - Removed: `employees.edit`
   - Added: `audit.view`

4. **Immediately check EMP003's permissions (before cache expires):**
   ```
   GET /api/access/employees/EMP003/permissions
   ```
   - Should return updated permissions: `["employees.view", "reports.view", "audit.view"]`
   - Verify cache was invalidated

5. **Also assign same employee to another role:**
   ```
   PUT /api/access/employees/EMP003/roles
   {
	 "roleIds": ["role_123", "role_viewer"]  // Manager + Viewer
   }
   ```

6. **Verify union includes both:**
   ```
   GET /api/access/employees/EMP003/permissions
   ```
   - Should include: 
	 - From Manager: `employees.view`, `reports.view`, `audit.view`
	 - From Viewer: `reports.view` (duplicate), `data.view`
	 - Result: `["audit.view", "data.view", "employees.view", "reports.view"]`

---

### Scenario 4: Empty Roles (No Permissions)

**Test Steps:**

1. **Assign employee EMP004 to no roles:**
   ```
   PUT /api/access/employees/EMP004/roles
   {
	 "roleIds": []
   }
   ```

2. **Verify no permissions:**
   ```
   GET /api/access/employees/EMP004/permissions
   ```
   - Should return: `[]` (empty array)

3. **Verify authorization fails:**
   - Any action → ❌ 403 Forbidden (no matching permission)

4. **Later, assign a role:**
   ```
   PUT /api/access/employees/EMP004/roles
   {
	 "roleIds": ["role_viewer"]
   }
   ```

5. **Verify permissions now work:**
   ```
   GET /api/access/employees/EMP004/permissions
   ```
   - Should return Viewer's permissions

---

### Scenario 5: Fresh Login Cache Test

**Test Steps:**

1. **Employee EMP005 logs in:**
   - Token includes claims with username='EMP005', companyId='COMP001'

2. **Call GET /api/access/my-permissions:**
   - Returns EMP005's current effective permissions
   - Result is cached

3. **Admin updates EMP005's roles (via different admin session):**
   ```
   PUT /api/access/employees/EMP005/roles
   {
	 "roleIds": ["role_123"]  // Assign Manager
   }
   ```

4. **EMP005 makes another request (within 5-minute cache window):**
   ```
   GET /api/access/my-permissions
   ```
   - Should return new permissions (cache was invalidated by assignment)

5. **Wait 5+ minutes, make same request:**
   ```
   GET /api/access/my-permissions
   ```
   - Should still return correct permissions (cache refreshed from DB)

---

### Scenario 6: Permission Inheritance Path

**Test Steps:**

1. **Create three roles:**
   - `role_base`: `["common.view"]`
   - `role_manager`: `["employees.view", "employees.edit"]`
   - `role_executive`: `["employees.view", "employees.edit", "employees.delete", "reports.executive"]`

2. **Assign EMP006 to all three roles:**
   ```
   PUT /api/access/employees/EMP006/roles
   {
	 "roleIds": ["role_base", "role_manager", "role_executive"]
   }
   ```

3. **Verify union (not hierarchy):**
   ```
   GET /api/access/employees/EMP006/permissions
   ```
   - Should return ALL 6 permissions (union, not highest privilege only):
	 - `common.view` ✅
	 - `employees.view` ✅
	 - `employees.edit` ✅
	 - `employees.delete` ✅
	 - `reports.executive` ✅

---

## Implementation Checklist

- [ ] Database migration `001_CreateRoleBasedAccessControl.sql` applied
- [ ] Models created:
  - [ ] `Role.cs`
  - [ ] `EmployeeRole.cs`
  - [ ] `AccessUserRoleSummary.cs`
  - [ ] `SaveRoleRequest.cs`
  - [ ] `UpdateRolePermissionsRequest.cs`
  - [ ] `AssignEmployeeRolesRequest.cs`
- [ ] Repository interfaces created:
  - [ ] `IRoleRepository.cs`
- [ ] Repository implementation:
  - [ ] `RoleRepository.cs`
- [ ] Service interfaces:
  - [ ] `IRolePermissionService.cs`
- [ ] Service implementation:
  - [ ] `RolePermissionService.cs`
- [ ] Controllers:
  - [ ] `AccessControllerV2.cs` (or update `AccessController.cs`)
- [ ] DI Registrations in `Program.cs`:
  - [ ] `IRoleRepository → RoleRepository` (Scoped)
  - [ ] `IRolePermissionService → RolePermissionService` (Scoped)
- [ ] Tests pass:
  - [ ] Scenario 1: Basic assignment
  - [ ] Scenario 2: Multiple roles union
  - [ ] Scenario 3: Permission update & cache
  - [ ] Scenario 4: Empty roles
  - [ ] Scenario 5: Fresh login
  - [ ] Scenario 6: Permission inheritance

---

## Migration from Old System (Optional)

If you need to migrate existing user-permission data to roles:

```sql
-- Example: Create roles based on existing permission patterns
-- This is application-specific and should be done carefully

-- Step 1: Create a "Full Access" role with all permissions
INSERT INTO dbo.Roles (RoleID, CompanyID, RoleName, Description, IsActive)
VALUES ('role_full', 'COMP001', 'Full Access', 'Has all permissions', 1);

-- Step 2: Migrate users who had all permissions
-- For each user in AccessPermissions with all columns = 1:
-- INSERT INTO dbo.EmployeeRoles (EmployeeID, CompanyID, RoleID)
-- VALUES (username, 'COMP001', 'role_full');
```

---

## Notes for Frontend Team

1. **Permission Keys:** Lowercase, dotted format (e.g., `employees.view`, `roles.manage`)
2. **Empty Roles Allowed:** Yes, employee can have zero roles and thus no permissions
3. **Multiple Roles:** Permissions combine as UNION (employee gets any permission from any role)
4. **Cache Duration:** 5 minutes - permission changes are reflected immediately but DB not hit every request
5. **Validation Errors:** Endpoints return 400 with descriptive messages - check the `message` field
6. **Unknown Permissions:** Sending an unknown permission key to `POST /roles` or `PUT /roles/{id}/permissions` returns 400

---

## Common Error Codes

| Code | Scenario | Example Response |
|------|----------|------------------|
| 400 | Invalid request | `"message": "Unknown permission: invalid.permission"` |
| 400 | Employee ID empty | `"message": "Employee ID cannot be empty."` |
| 400 | Role not found | `"message": "Role role_xyz does not exist."` |
| 403 | Missing permission | User lacks `roles.manage` permission |
| 404 | Resource not found | Role doesn't exist |
| 500 | Server error | Check logs, contact support |
