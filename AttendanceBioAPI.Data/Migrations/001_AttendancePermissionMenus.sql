-- Registers this app's permissions in the existing menu table. Safe to run more than once.
-- ParentId stays NULL so the ERP menu and its role screen ignore these rows.
INSERT INTO dbo.MainMenu (Name, Controller, Action, ParentId, IsModuleVisible)
SELECT N'Attendance: ' + p.PermissionKey, N'AttendanceBio', p.PermissionKey, NULL, 0
FROM (VALUES
    (N'attendance.view'),
    (N'reports.view'),
    (N'employees.view'),
    (N'employees.manage'),
    (N'devices.view'),
    (N'devices.manage'),
    (N'leave.view'),
    (N'leave.manage'),
    (N'leave.approve'),
    (N'leave.self'),
    (N'companies.manage'),
    (N'settings.manage'),
    (N'roles.manage'),
    (N'users.manage')
) AS p(PermissionKey)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.MainMenu m
    WHERE m.Controller = N'AttendanceBio' AND m.Action = p.PermissionKey
);
