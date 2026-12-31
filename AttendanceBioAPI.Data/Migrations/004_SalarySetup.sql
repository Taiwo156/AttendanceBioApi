-- Salary setup: tables for statutory rules, employee tax details and salary history,
-- plus the payroll permissions. Safe to run more than once.
IF OBJECT_ID(N'dbo.PayrollRuleSets', N'U') IS NULL
    CREATE TABLE dbo.PayrollRuleSets
    (
        CompanyID    nvarchar(36)  NOT NULL,
        DivisionID   nvarchar(36)  NOT NULL,
        DepartmentID nvarchar(36)  NOT NULL,
        RulesJson    nvarchar(max) NOT NULL,
        UpdatedBy    nvarchar(36)  NOT NULL,
        UpdatedAt    datetime      NOT NULL,
        CONSTRAINT PK_PayrollRuleSets PRIMARY KEY (CompanyID, DivisionID, DepartmentID)
    );
GO

IF OBJECT_ID(N'dbo.PayrollTaxProfiles', N'U') IS NULL
    CREATE TABLE dbo.PayrollTaxProfiles
    (
        CompanyID        nvarchar(36)  NOT NULL,
        DivisionID       nvarchar(36)  NOT NULL,
        DepartmentID     nvarchar(36)  NOT NULL,
        EmployeeID       nvarchar(36)  NOT NULL,
        AnnualRent       decimal(19,2) NOT NULL,
        PensionEnabled   bit           NOT NULL,
        NhfEnabled       bit           NOT NULL,
        VoluntaryPension decimal(19,2) NOT NULL,
        Nhis             decimal(19,2) NOT NULL,
        LifeAssurance    decimal(19,2) NOT NULL,
        MortgageInterest decimal(19,2) NOT NULL,
        UpdatedBy        nvarchar(36)  NOT NULL,
        UpdatedAt        datetime      NOT NULL,
        CONSTRAINT PK_PayrollTaxProfiles PRIMARY KEY (CompanyID, DivisionID, DepartmentID, EmployeeID)
    );
GO

IF OBJECT_ID(N'dbo.PayrollSalaryHistory', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.PayrollSalaryHistory
    (
        Id           int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollSalaryHistory PRIMARY KEY,
        CompanyID    nvarchar(36)  NOT NULL,
        DivisionID   nvarchar(36)  NOT NULL,
        DepartmentID nvarchar(36)  NOT NULL,
        EmployeeID   nvarchar(36)  NOT NULL,
        ChangedAt    datetime      NOT NULL,
        ChangedBy    nvarchar(36)  NOT NULL,
        GrossPay     decimal(19,2) NOT NULL,
        NetPay       decimal(19,2) NOT NULL,
        Note         nvarchar(500) NULL,
        SnapshotJson nvarchar(max) NOT NULL
    );

    CREATE INDEX IX_PayrollSalaryHistory_Employee
        ON dbo.PayrollSalaryHistory (CompanyID, DivisionID, DepartmentID, EmployeeID, Id);
END
GO

INSERT INTO dbo.MainMenu (Name, Controller, Action, ParentId, IsModuleVisible)
SELECT N'Attendance: ' + p.PermissionKey, N'AttendanceBio', p.PermissionKey, NULL, 0
FROM (VALUES (N'payroll.view'), (N'payroll.manage')) AS p(PermissionKey)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.MainMenu m
    WHERE m.Controller = N'AttendanceBio' AND m.Action = p.PermissionKey
);
GO

-- Gives payroll to the Administrator and Finance Manager roles this app already set up.
INSERT INTO dbo.RoleAccessPermission
    (CompanyID, DivisionID, DepartmentID, RoleId, MenuId, CanInsert, CanUpdate, CanDelete)
SELECT r.CompanyID, r.DivisionID, r.DepartmentID, r.RoleId, m.MenuId, 0, 0, 0
FROM dbo.Roles r
CROSS JOIN (
    SELECT MIN(MenuId) AS MenuId FROM dbo.MainMenu
    WHERE Controller = N'AttendanceBio' AND Action IN (N'payroll.view', N'payroll.manage')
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
