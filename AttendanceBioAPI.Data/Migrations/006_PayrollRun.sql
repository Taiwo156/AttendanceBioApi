-- Monthly payroll runs. Approved runs are also posted to the existing
-- PayrollHRPayrollPeriod and PayrollHRPayrollYearPayFile tables. Safe to run more than once.
IF OBJECT_ID(N'dbo.PayrollRuns', N'U') IS NULL
    CREATE TABLE dbo.PayrollRuns
    (
        Id              int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollRuns PRIMARY KEY,
        CompanyID       nvarchar(36)  NOT NULL,
        DivisionID      nvarchar(36)  NOT NULL,
        DepartmentID    nvarchar(36)  NOT NULL,
        PeriodMonth     date          NOT NULL,   -- first day of the month
        Status          nvarchar(20)  NOT NULL,   -- Draft, Submitted or Approved
        CalculatedBy    nvarchar(36)  NULL,
        CalculatedAt    datetime      NULL,
        SubmittedBy     nvarchar(36)  NULL,
        SubmittedAt     datetime      NULL,
        ApprovedBy      nvarchar(36)  NULL,
        ApprovedAt      datetime      NULL,
        DecisionComment nvarchar(500) NULL,
        CONSTRAINT UX_PayrollRuns_Month UNIQUE (CompanyID, DivisionID, DepartmentID, PeriodMonth)
    );
GO

IF OBJECT_ID(N'dbo.PayrollRunEmployees', N'U') IS NULL
    CREATE TABLE dbo.PayrollRunEmployees
    (
        RunId          int           NOT NULL CONSTRAINT FK_PayrollRunEmployees_Run
                                     REFERENCES dbo.PayrollRuns (Id) ON DELETE CASCADE,
        EmployeeID     nvarchar(36)  NOT NULL,
        EmployeeName   nvarchar(200) NOT NULL,
        Department     nvarchar(100) NULL,
        GrossPay       decimal(19,2) NOT NULL,
        Paye           decimal(19,2) NOT NULL,
        Deductions     decimal(19,2) NOT NULL,
        NetPay         decimal(19,2) NOT NULL,
        EmployerCost   decimal(19,2) NOT NULL,
        PayslipJson    nvarchar(max) NOT NULL,
        CONSTRAINT PK_PayrollRunEmployees PRIMARY KEY (RunId, EmployeeID)
    );
GO

IF OBJECT_ID(N'dbo.PayrollRunAdjustments', N'U') IS NULL
    CREATE TABLE dbo.PayrollRunAdjustments
    (
        Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollRunAdjustments PRIMARY KEY,
        RunId      int           NOT NULL CONSTRAINT FK_PayrollRunAdjustments_Run
                                 REFERENCES dbo.PayrollRuns (Id) ON DELETE CASCADE,
        EmployeeID nvarchar(36)  NOT NULL,
        Code       nvarchar(36)  NOT NULL,
        Kind       nvarchar(1)   NOT NULL,        -- P earning, D deduction
        Amount     decimal(19,2) NOT NULL,
        Note       nvarchar(200) NULL,
        AddedBy    nvarchar(36)  NOT NULL
    );
GO
