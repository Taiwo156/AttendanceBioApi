namespace AttendanceBioAPI.Data.Security;

/// <summary>
/// Helper for validating database column names to prevent SQL injection.
/// Column names must be alphanumeric (including underscore) only.
/// </summary>
public static class ColumnNameValidator
{
    private static readonly System.Text.RegularExpressions.Regex SafeColumnPattern = 
        new(@"^[a-zA-Z_][a-zA-Z0-9_]*$", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Validates that a column name is safe for use in SQL queries.
    /// Column names must start with a letter or underscore, followed by alphanumeric characters or underscores.
    /// </summary>
    public static bool IsSafeColumnName(string columnName)
    {
        return !string.IsNullOrWhiteSpace(columnName) && SafeColumnPattern.IsMatch(columnName);
    }

    /// <summary>
    /// Validates multiple column names.
    /// </summary>
    public static bool AreSafeColumnNames(IEnumerable<string> columnNames)
    {
        return columnNames?.All(IsSafeColumnName) ?? false;
    }
}
