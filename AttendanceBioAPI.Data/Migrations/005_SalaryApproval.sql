-- Salary changes wait for approval. Each history row is now a change request. Safe to run more than once.
IF COL_LENGTH(N'dbo.PayrollSalaryHistory', N'Status') IS NULL
    ALTER TABLE dbo.PayrollSalaryHistory ADD
        Status          nvarchar(20)  NOT NULL CONSTRAINT DF_PayrollSalaryHistory_Status DEFAULT N'Approved',
        DecidedBy       nvarchar(36)  NULL,
        DecidedAt       datetime      NULL,
        DecisionComment nvarchar(500) NULL;
GO

-- Only one change per employee can be waiting at a time.
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_PayrollSalaryHistory_Pending')
    CREATE UNIQUE INDEX UX_PayrollSalaryHistory_Pending
        ON dbo.PayrollSalaryHistory (CompanyID, DivisionID, DepartmentID, EmployeeID)
        WHERE Status = N'Pending';
GO
