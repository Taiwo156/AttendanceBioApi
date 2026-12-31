-- Separates approving payroll and changing its rules from preparing it. Safe to run more than once.
IF COL_LENGTH(N'dbo.PayrollRuns', N'Preparers') IS NULL
    ALTER TABLE dbo.PayrollRuns ADD Preparers nvarchar(2000) NULL;   -- everyone who worked on the run, as |name|
GO

INSERT INTO dbo.MainMenu (Name, Controller, Action, ParentId, IsModuleVisible)
SELECT N'Attendance: ' + p.PermissionKey, N'AttendanceBio', p.PermissionKey, NULL, 0
FROM (VALUES (N'payroll.approve'), (N'payroll.configure')) AS p(PermissionKey)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.MainMenu m
    WHERE m.Controller = N'AttendanceBio' AND m.Action = p.PermissionKey
);
GO

INSERT INTO dbo.RoleAccessPermission
    (CompanyID, DivisionID, DepartmentID, RoleId, MenuId, CanInsert, CanUpdate, CanDelete)
SELECT r.CompanyID, r.DivisionID, r.DepartmentID, r.RoleId, m.MenuId, 0, 0, 0
FROM dbo.Roles r
CROSS JOIN (
    SELECT MIN(MenuId) AS MenuId FROM dbo.MainMenu
    WHERE Controller = N'AttendanceBio' AND Action IN (N'payroll.approve', N'payroll.configure')
    GROUP BY Action
) m
WHERE r.RoleName IN (N'Administrator', N'Finance Manager')
  AND EXISTS (
        SELECT 1 FROM dbo.RoleAccessPermission p
        INNER JOIN dbo.MainMenu a ON a.MenuId = p.MenuId AND a.Controller = N'AttendanceBio'
        WHERE p.CompanyID = r.CompanyID AND p.DivisionID = r.DivisionID
          AND p.DepartmentID = r.DepartmentID AND p.RoleId = r.RoleId)
  AND NOT EXISTS (
        SELECT 1 FROM dbo.RoleAccessPermission p
        WHERE p.CompanyID = r.CompanyID AND p.DivisionID = r.DivisionID
          AND p.DepartmentID = r.DepartmentID AND p.RoleId = r.RoleId AND p.MenuId = m.MenuId);
GO
