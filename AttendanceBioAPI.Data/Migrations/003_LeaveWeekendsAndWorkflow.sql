-- Weekend setting per leave type, and leave approval workflows. Safe to run more than once.
IF COL_LENGTH(N'dbo.PayrollHRPayrollLeaveType', N'ExcludeWeekends') IS NULL
    ALTER TABLE dbo.PayrollHRPayrollLeaveType ADD ExcludeWeekends bit NULL;
GO

IF OBJECT_ID(N'dbo.WorkflowSteps', N'U') IS NULL
    CREATE TABLE dbo.WorkflowSteps
    (
        CompanyID     nvarchar(36) NOT NULL,
        DivisionID    nvarchar(36) NOT NULL,
        DepartmentID  nvarchar(36) NOT NULL,
        RequestType   nvarchar(30) NOT NULL,
        StepNo        int          NOT NULL,
        ApproverType  nvarchar(20) NOT NULL,   -- LineManager, Role or User
        ApproverValue nvarchar(36) NULL,       -- role id or username
        MinDays       int          NULL,       -- step applies only from this many days
        CONSTRAINT PK_WorkflowSteps PRIMARY KEY (CompanyID, DivisionID, DepartmentID, RequestType, StepNo)
    );
GO

IF OBJECT_ID(N'dbo.WorkflowRequestSteps', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WorkflowRequestSteps
    (
        Id            int IDENTITY(1,1) NOT NULL CONSTRAINT PK_WorkflowRequestSteps PRIMARY KEY,
        CompanyID     nvarchar(36)  NOT NULL,
        DivisionID    nvarchar(36)  NOT NULL,
        DepartmentID  nvarchar(36)  NOT NULL,
        RequestType   nvarchar(30)  NOT NULL,
        RequestId     nvarchar(72)  NOT NULL,
        StepNo        int           NOT NULL,
        ApproverType  nvarchar(20)  NOT NULL,
        ApproverValue nvarchar(36)  NULL,
        Status        nvarchar(20)  NOT NULL,  -- Pending, Approved, Rejected or Skipped
        DecidedBy     nvarchar(36)  NULL,
        DecidedAt     datetime      NULL,
        Comment       nvarchar(500) NULL
    );

    CREATE INDEX IX_WorkflowRequestSteps_Request
        ON dbo.WorkflowRequestSteps (CompanyID, DivisionID, DepartmentID, RequestType, RequestId, StepNo);
END
GO
