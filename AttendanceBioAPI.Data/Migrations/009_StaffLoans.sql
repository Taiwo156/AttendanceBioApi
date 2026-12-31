-- Staff loans repaid through payroll. Safe to run more than once.
IF OBJECT_ID(N'dbo.LoanTypes', N'U') IS NULL
    CREATE TABLE dbo.LoanTypes
    (
        Id                  int IDENTITY(1,1) NOT NULL CONSTRAINT PK_LoanTypes PRIMARY KEY,
        CompanyID           nvarchar(36) NOT NULL,
        DivisionID          nvarchar(36) NOT NULL,
        DepartmentID        nvarchar(36) NOT NULL,
        Name                nvarchar(40) NOT NULL,
        MaxTenureMonths     int          NOT NULL,
        InterestRate        decimal(5,2) NOT NULL CONSTRAINT DF_LoanTypes_Rate DEFAULT 0,
        MaxDeductionPercent decimal(5,2) NOT NULL CONSTRAINT DF_LoanTypes_Max DEFAULT 40,
        Active              bit          NOT NULL CONSTRAINT DF_LoanTypes_Active DEFAULT 1,
        CONSTRAINT UQ_LoanTypes_Name UNIQUE (CompanyID, DivisionID, DepartmentID, Name)
    );
GO

IF OBJECT_ID(N'dbo.StaffLoans', N'U') IS NULL
    CREATE TABLE dbo.StaffLoans
    (
        Id                 int IDENTITY(1,1) NOT NULL CONSTRAINT PK_StaffLoans PRIMARY KEY,
        CompanyID          nvarchar(36)  NOT NULL,
        DivisionID         nvarchar(36)  NOT NULL,
        DepartmentID       nvarchar(36)  NOT NULL,
        EmployeeID         nvarchar(36)  NOT NULL,
        LoanTypeId         int           NOT NULL CONSTRAINT FK_StaffLoans_Type REFERENCES dbo.LoanTypes (Id),
        Principal          decimal(19,2) NOT NULL,
        InterestRate       decimal(5,2)  NOT NULL,
        Interest           decimal(19,2) NOT NULL,
        TotalRepayable     decimal(19,2) NOT NULL,
        TenureMonths       int           NOT NULL,
        MonthlyInstallment decimal(19,2) NOT NULL,
        AmountPaid         decimal(19,2) NOT NULL,
        RemainingBalance   decimal(19,2) NOT NULL,
        StartMonth         date          NOT NULL,
        Status             nvarchar(20)  NOT NULL,   -- PendingApproval, Active, Completed, Rejected, Cancelled
        Reason             nvarchar(500) NULL,
        RequestedBy        nvarchar(36)  NOT NULL,
        RequestedAt        datetime      NOT NULL,
        DecidedBy          nvarchar(36)  NULL,
        DecidedAt          datetime      NULL,
        DecisionComment    nvarchar(500) NULL,
        ClosedAt           datetime      NULL,
        ClosingNote        nvarchar(500) NULL
    );
GO

-- One request at a time per employee.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_StaffLoans_Pending')
    CREATE UNIQUE INDEX UX_StaffLoans_Pending
        ON dbo.StaffLoans (CompanyID, DivisionID, DepartmentID, EmployeeID)
        WHERE Status = N'PendingApproval';
GO

IF OBJECT_ID(N'dbo.LoanRepaymentSchedules', N'U') IS NULL
    CREATE TABLE dbo.LoanRepaymentSchedules
    (
        Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_LoanRepaymentSchedules PRIMARY KEY,
        LoanId        int           NOT NULL CONSTRAINT FK_LoanSchedules_Loan REFERENCES dbo.StaffLoans (Id),
        InstallmentNo int           NOT NULL,   -- 0 marks a paused month
        DueMonth      date          NOT NULL,
        Principal     decimal(19,2) NOT NULL,
        Interest      decimal(19,2) NOT NULL,
        Amount        decimal(19,2) NOT NULL,
        Status        nvarchar(20)  NOT NULL,   -- Scheduled, Paid, Paused, Settled, Cancelled
        PaidRunId     int           NULL,
        PaidAt        datetime      NULL,
        Note          nvarchar(200) NULL
    );
GO

INSERT INTO dbo.MainMenu (Name, Controller, Action, ParentId, IsModuleVisible)
SELECT N'Attendance: ' + p.PermissionKey, N'AttendanceBio', p.PermissionKey, NULL, 0
FROM (VALUES (N'loans.view'), (N'loans.request'), (N'loans.manage'), (N'loans.approve')) AS p(PermissionKey)
WHERE NOT EXISTS (
    SELECT 1 FROM dbo.MainMenu m WHERE m.Controller = N'AttendanceBio' AND m.Action = p.PermissionKey);
GO

-- Existing roles: everyone may request; finance approves; the payroll officer prepares.
INSERT INTO dbo.RoleAccessPermission
    (CompanyID, DivisionID, DepartmentID, RoleId, MenuId, CanInsert, CanUpdate, CanDelete)
SELECT r.CompanyID, r.DivisionID, r.DepartmentID, r.RoleId, m.MenuId, 0, 0, 0
FROM dbo.Roles r
CROSS JOIN (
    SELECT Action, MIN(MenuId) AS MenuId FROM dbo.MainMenu
    WHERE Controller = N'AttendanceBio' AND Action LIKE N'loans.%'
    GROUP BY Action
) m
WHERE (m.Action = N'loans.request'
       OR r.RoleName IN (N'Administrator', N'Finance Manager')
       OR (r.RoleName = N'Payroll Officer' AND m.Action <> N'loans.approve')
       OR (r.RoleName = N'Auditor' AND m.Action = N'loans.view'))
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
