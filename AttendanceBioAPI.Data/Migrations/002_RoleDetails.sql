-- Role description and hierarchy level. Safe to run more than once.
IF COL_LENGTH(N'dbo.Roles', N'Description') IS NULL
    ALTER TABLE dbo.Roles ADD Description nvarchar(500) NULL;
GO

IF COL_LENGTH(N'dbo.Roles', N'HierarchyLevel') IS NULL
    ALTER TABLE dbo.Roles ADD HierarchyLevel int NULL;
GO
