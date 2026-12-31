-- Payment and statutory details. Bank, account number, TIN, PFA and RSA PIN live on PayrollEmployees.
-- It has no account-name or NHF-number column, so those are kept here. Safe to run more than once.
IF OBJECT_ID(N'dbo.PayrollPaymentDetails', N'U') IS NULL
    CREATE TABLE dbo.PayrollPaymentDetails
    (
        CompanyID    nvarchar(36)  NOT NULL,
        DivisionID   nvarchar(36)  NOT NULL,
        DepartmentID nvarchar(36)  NOT NULL,
        EmployeeID   nvarchar(36)  NOT NULL,
        AccountName  nvarchar(100) NULL,
        NhfNumber    nvarchar(36)  NULL,
        UpdatedBy    nvarchar(36)  NOT NULL,
        UpdatedAt    datetime      NOT NULL,
        CONSTRAINT PK_PayrollPaymentDetails PRIMARY KEY (CompanyID, DivisionID, DepartmentID, EmployeeID)
    );
GO

IF OBJECT_ID(N'dbo.PayrollPaymentChanges', N'U') IS NULL
    CREATE TABLE dbo.PayrollPaymentChanges
    (
        Id              int IDENTITY(1,1) NOT NULL CONSTRAINT PK_PayrollPaymentChanges PRIMARY KEY,
        CompanyID       nvarchar(36)  NOT NULL,
        DivisionID      nvarchar(36)  NOT NULL,
        DepartmentID    nvarchar(36)  NOT NULL,
        EmployeeID      nvarchar(36)  NOT NULL,
        ChangedAt       datetime      NOT NULL,
        ChangedBy       nvarchar(36)  NOT NULL,
        CurrentJson     nvarchar(max) NOT NULL,
        ProposedJson    nvarchar(max) NOT NULL,
        Status          nvarchar(20)  NOT NULL,
        DecidedBy       nvarchar(36)  NULL,
        DecidedAt       datetime      NULL,
        DecisionComment nvarchar(500) NULL
    );
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UX_PayrollPaymentChanges_Pending')
    CREATE UNIQUE INDEX UX_PayrollPaymentChanges_Pending
        ON dbo.PayrollPaymentChanges (CompanyID, DivisionID, DepartmentID, EmployeeID)
        WHERE Status = N'Pending';
GO
