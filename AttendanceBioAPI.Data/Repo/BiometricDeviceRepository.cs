using AttendanceBioApi.Data.Database;
using AttendanceBioApi.Models;
using AttendanceBioApi.Models.Auth;
using AttendanceBioApi.Models.Requests;
using AttendanceBioAPI.Data.Common.Filtering;
using AttendanceBioAPI.Data.Interfaces;
using AttendanceBioAPI.Data.Models.Biometric;
using AttendanceBioAPI.Data.Models.Requests;
using Dapper;
using Microsoft.Extensions.Logging;

namespace AttendanceBioAPI.Data.Repo
{
    public class BiometricDeviceRepository : IBiometricDeviceRepository
    {
        private readonly ISqlConnectionFactory _sqlConnectionFactory;
        private readonly ILogger<BiometricDeviceRepository> _logger;
        private readonly QueryFilterBuilder _queryFilterBuilder;

        public BiometricDeviceRepository(
            ISqlConnectionFactory sqlConnectionFactory,
            ILogger<BiometricDeviceRepository> logger,
            QueryFilterBuilder queryFilterBuilder
            )
        {
            _sqlConnectionFactory = sqlConnectionFactory;
            _logger = logger;
            _queryFilterBuilder = queryFilterBuilder;
        }

        public async Task<QueryFilterResult<BiometricDevice>> GetAllAsync(
    ListFilterRequest request,
    AuthenticatedUser loggedInUser,
    CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();

            await connection.OpenAsync(cancellationToken);

            var configuration = _queryFilterBuilder.Configure(config =>
            {
                config
                    .Alias("d")

                    .Map(nameof(BiometricDevice.DeviceId), "DeviceID")
                    .Map(nameof(BiometricDevice.CompanyId), "CompanyID")
                    .Map(nameof(BiometricDevice.DivisionId), "DivisionID")
                    .Map(nameof(BiometricDevice.DepartmentId), "DepartmentID")
                    .Map(nameof(BiometricDevice.BranchCode), "BranchCode")
                    .Map(nameof(BiometricDevice.DeviceName), "DeviceName")
                    .Map(nameof(BiometricDevice.Manufacturer), "Manufacturer")
                    .Map(nameof(BiometricDevice.Model), "Model")
                    .Map(nameof(BiometricDevice.SerialNumber), "SerialNumber")
                    .Map(nameof(BiometricDevice.DeviceNumber), "DeviceNumber")
                    .Map(nameof(BiometricDevice.DeviceType), "DeviceType")
                    .Map(nameof(BiometricDevice.IpAddress), "IPAddress")
                    .Map(nameof(BiometricDevice.Port), "Port")
                    .Map(nameof(BiometricDevice.Enabled), "Enabled")
                    .Map(nameof(BiometricDevice.AutomaticSync), "AutomaticSync")
                    .Map(nameof(BiometricDevice.CreatedAt), "CreatedAt")
                    .Map(nameof(BiometricDevice.UpdatedAt), "UpdatedAt")

                    .Search(
                        nameof(BiometricDevice.DeviceId),
                        nameof(BiometricDevice.DeviceName),
                        nameof(BiometricDevice.Manufacturer),
                        nameof(BiometricDevice.Model),
                        nameof(BiometricDevice.SerialNumber),
                        nameof(BiometricDevice.DeviceType),
                        nameof(BiometricDevice.IpAddress),
                        nameof(BiometricDevice.BranchCode))

                    .Filter(
                        nameof(BiometricDevice.BranchCode),
                        nameof(BiometricDevice.Manufacturer),
                        nameof(BiometricDevice.DeviceType),
                        nameof(BiometricDevice.Enabled),
                        nameof(BiometricDevice.AutomaticSync))

                    .Sort(
                        nameof(BiometricDevice.DeviceName),
                        nameof(BiometricDevice.Manufacturer),
                        nameof(BiometricDevice.DeviceType),
                        nameof(BiometricDevice.CreatedAt),
                        nameof(BiometricDevice.UpdatedAt),
                        nameof(BiometricDevice.BranchCode),
                        nameof(BiometricDevice.DeviceNumber));
            });

            var parameters = new DynamicParameters();

            var whereClause =
                _queryFilterBuilder.BuildWhereClause(
                    request,
                    configuration,

                    parameters);

            var orderBy =
                _queryFilterBuilder.BuildOrderBy(
                    request,
                    configuration);

            if (string.IsNullOrWhiteSpace(orderBy))
            {
                orderBy = " ORDER BY d.DeviceName ASC";
            }

            var countSql = $"""
        SELECT COUNT(*)
        FROM dbo.BiometricDevice d
        {whereClause}
        """;

            var total = await connection.ExecuteScalarAsync<int>(
                new CommandDefinition(
                    countSql,
                    parameters,
                    cancellationToken: cancellationToken));

            var pagination =
                _queryFilterBuilder.BuildPagination(
                    request,
                    parameters);

            var sql = $"""
        SELECT
            d.DeviceID AS DeviceId,

            d.CompanyID AS CompanyId,
            d.DivisionID AS DivisionId,
            d.DepartmentID AS DepartmentId,
            d.BranchCode AS BranchCode,

            ISNULL(b.BranchName, '') AS BranchName,

            d.DeviceName AS DeviceName,
            d.Manufacturer AS Manufacturer,
            ISNULL(d.Model, '') AS Model,
            ISNULL(d.SerialNumber, '') AS SerialNumber,

            d.DeviceNumber AS DeviceNumber,
            ISNULL(d.DeviceType, '') AS DeviceType,

            d.IPAddress AS IpAddress,
            d.Port AS Port,
            d.CommKey AS CommKey,
            d.ConnectionMode AS ConnectionMode,
            d.RequireAuthKey AS RequireAuthKey,
            ISNULL(d.AuthKey, '') AS AuthKey,

            d.Enabled AS Enabled,
            d.AutomaticSync AS AutomaticSync,

            d.CreatedAt AS CreatedAt,
            d.UpdatedAt AS UpdatedAt

        FROM dbo.BiometricDevice d

        LEFT JOIN dbo.CompanyBranch b
            ON b.CompanyID = d.CompanyID
            AND b.DivisionID = d.DivisionID
            AND b.DepartmentID = d.DepartmentID
            AND b.BranchCode = d.BranchCode

        {whereClause}
        {orderBy}
        {pagination}
        """;

            var devices = await connection.QueryAsync<BiometricDevice>(
                new CommandDefinition(
                    sql,
                    parameters,
                    cancellationToken: cancellationToken));

            return new QueryFilterResult<BiometricDevice>
            {
                Items = devices.ToList(),
                Total = total,
                Page = request.Page,
                Limit = request.Limit
            };
        }

        public async Task<IReadOnlyCollection<BiometricDevice>> GetAllForSyncAsync(
            CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();

            await connection.OpenAsync(cancellationToken);

            var devices = await connection.QueryAsync<BiometricDevice>(
                new CommandDefinition(
                    """
            SELECT
                d.DeviceID AS DeviceId,

                d.CompanyID AS CompanyId,
                d.DivisionID AS DivisionId,
                d.DepartmentID AS DepartmentId,
                d.BranchCode AS BranchCode,

                ISNULL(b.BranchName, '') AS BranchName,

                d.DeviceName AS DeviceName,
                d.Manufacturer AS Manufacturer,
                ISNULL(d.Model, '') AS Model,
                ISNULL(d.SerialNumber, '') AS SerialNumber,

                d.DeviceNumber AS DeviceNumber,
                ISNULL(d.DeviceType, '') AS DeviceType,

                d.IPAddress AS IpAddress,
                d.Port AS Port,
                d.CommKey AS CommKey,
                d.ConnectionMode AS ConnectionMode,

                d.RequireAuthKey AS RequireAuthKey,
                ISNULL(d.AuthKey, '') AS AuthKey,

                d.Enabled AS Enabled,
                d.AutomaticSync AS AutomaticSync,

                d.CreatedAt AS CreatedAt,
                d.UpdatedAt AS UpdatedAt

            FROM dbo.BiometricDevice d

            LEFT JOIN dbo.CompanyBranch b
                ON b.CompanyID = d.CompanyID
                AND b.DivisionID = d.DivisionID
                AND b.DepartmentID = d.DepartmentID
                AND b.BranchCode = d.BranchCode

            ORDER BY d.DeviceName
            """,
                    cancellationToken: cancellationToken));

            return devices.ToList();
        }
        public async Task<BiometricDevice?> GetBySerialNumberAsync(string serialNumber, CancellationToken ct = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(ct);

            var command = new CommandDefinition(
                "SELECT * FROM dbo.BiometricDevice WHERE SerialNumber = @SN",
                new { SN = serialNumber },
                cancellationToken: ct);

            return await connection.QueryFirstOrDefaultAsync<BiometricDevice>(command);
        }

        public async Task<BiometricDevice?> GetByIdAsync(
            string deviceId,
            CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();

            await connection.OpenAsync(cancellationToken);

            return await connection.QueryFirstOrDefaultAsync<BiometricDevice>(@"
            SELECT
                d.DeviceID AS DeviceId,

                d.CompanyID AS CompanyId,
                d.DivisionID AS DivisionId,
                d.DepartmentID AS DepartmentId,
                d.BranchCode AS BranchCode,

                ISNULL(b.BranchName, '') AS BranchName,

                d.DeviceName AS DeviceName,
                d.Manufacturer AS Manufacturer,
                ISNULL(d.Model, '') AS Model,
                ISNULL(d.SerialNumber, '') AS SerialNumber,

                d.DeviceNumber AS DeviceNumber,
                ISNULL(d.DeviceType, '') AS DeviceType,

                d.IPAddress AS IpAddress,
                d.Port AS Port,
                d.CommKey AS CommKey,
                d.ConnectionMode AS ConnectionMode,
                d.RequireAuthKey AS RequireAuthKey,
                ISNULL(d.AuthKey, '') AS AuthKey,

                d.Enabled AS Enabled,
                d.AutomaticSync AS AutomaticSync,

                d.CreatedAt AS CreatedAt,
                d.UpdatedAt AS UpdatedAt

            FROM dbo.BiometricDevice d

            LEFT JOIN dbo.CompanyBranch b
                ON b.CompanyID = d.CompanyID
                AND b.DivisionID = d.DivisionID
                AND b.DepartmentID = d.DepartmentID
                AND b.BranchCode = d.BranchCode

            WHERE d.DeviceID = @DeviceId
        ",
            new { DeviceId = deviceId });
        }

        public async Task<BiometricDevice> CreateAsync(
    BiometricDevice device,
    CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();

            await connection.OpenAsync(cancellationToken);

            await connection.ExecuteAsync(@"
            INSERT INTO dbo.BiometricDevice
            (
                DeviceID,

                CompanyID,
                DivisionID,
                DepartmentID,
                BranchCode,

                DeviceName,
                Manufacturer,
                Model,
                SerialNumber,

                DeviceNumber,
                DeviceType,

                IPAddress,
                Port,
                CommKey,

                RequireAuthKey,    -- ✅ Fixed: Just the column name
                AuthKey,           -- ✅ Fixed: Just the column name

                Enabled,
                AutomaticSync,
                ConnectionMode,

                CreatedAt,
                UpdatedAt
            )
            VALUES
            (
                @DeviceId,

                @CompanyId,
                @DivisionId,
                @DepartmentId,
                @BranchCode,

                @DeviceName,
                @Manufacturer,
                @Model,
                @SerialNumber,

                @DeviceNumber,
                @DeviceType,

                @IpAddress,
                @Port,
                @CommKey,
                
                @RequireAuthKey, 
                @AuthKey,

                @Enabled,
                @AutomaticSync,
                @ConnectionMode,

                GETDATE(),
                NULL
            )
        ", device);

            return device;
        }

        public async Task<bool> UpdateAsync(
            BiometricDevice device,
            CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();

            await connection.OpenAsync(cancellationToken);

            var affected = await connection.QuerySingleAsync<int>(@"
            UPDATE dbo.BiometricDevice
            SET
                CompanyID = @CompanyId,
                DivisionID = @DivisionId,
                DepartmentID = @DepartmentId,
                BranchCode = @BranchCode,

                DeviceName = @DeviceName,
                Manufacturer = @Manufacturer,
                Model = @Model,
                SerialNumber = @SerialNumber,

                DeviceNumber = @DeviceNumber,
                DeviceType = @DeviceType,

                IPAddress = @IpAddress,
                Port = @Port,
                CommKey = @CommKey,
                RequireAuthKey = @RequireAuthKey, 
                AuthKey = @AuthKey,

                Enabled = @Enabled,
                AutomaticSync = @AutomaticSync,
                ConnectionMode = @ConnectionMode,

                UpdatedAt = GETDATE()

            WHERE DeviceID = @DeviceId;
            SELECT @@ROWCOUNT;
        ", device);

            _logger.LogInformation(
                "Biometric device update affected {AffectedRows} row(s). DeviceId={DeviceId}",
                affected,
                device.DeviceId);

            return affected > 0;
        }

        public async Task<bool> DeleteAsync(
            string deviceId,
            CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();

            await connection.OpenAsync(cancellationToken);

            var affected = await connection.ExecuteAsync(@"
            DELETE FROM dbo.BiometricDevice
            WHERE DeviceID = @DeviceId
        ",
            new { DeviceId = deviceId });

            return affected > 0;
        }


        public async Task<DateTime?> GetLastSyncAttemptBySerialAsync(
            string serialNumber,
            string companyId,
            CancellationToken cancellationToken = default)
        {
            const string sql = @"
            SELECT s.LastAttemptAt
            FROM dbo.BiometricDevice d
            LEFT JOIN dbo.BiometricDeviceSyncState s ON s.DeviceId = d.DeviceID
            WHERE d.SerialNumber = @SerialNumber
              AND d.CompanyID = @CompanyId";

            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);

            var result = await connection.QueryFirstOrDefaultAsync<DateTime?>(sql, new
            {
                SerialNumber = serialNumber,
                CompanyId = companyId
            });

            return result;
        }

        public async Task<bool> TriggerSyncAsync(
            string serialNumber,
            List<string>? pins,
            CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);
            string? pendingPushPins =
                pins is null ? null :
                pins.Count == 0 ? string.Empty :
                string.Join(",", pins);

            var affected = await connection.ExecuteAsync(new CommandDefinition(@"
        UPDATE dbo.BiometricDevice
        SET SyncPending       = 1,
            DeletePending     = 0,
            PendingPushPins   = @Pins,
            PendingDeletePins = NULL,
            UpdatedAt         = GETDATE()
        WHERE SerialNumber = @SN", new { SN = serialNumber, Pins = pendingPushPins },
                cancellationToken: cancellationToken));

            return affected > 0;
        }

        public async Task<bool> TriggerDeleteAsync(
            string serialNumber,
            List<string>? pins,
            CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);
            string? pendingDeletePins =
                pins is null ? null :
                pins.Count == 0 ? string.Empty :
                string.Join(",", pins);

            var affected = await connection.ExecuteAsync(new CommandDefinition(@"
        UPDATE dbo.BiometricDevice
        SET DeletePending     = 1,
            SyncPending       = 0,
            PendingDeletePins = @Pins,
            PendingPushPins   = NULL,
            UpdatedAt         = GETDATE()
        WHERE SerialNumber = @SN", new { SN = serialNumber, Pins = pendingDeletePins },
                cancellationToken: cancellationToken));

            return affected > 0;
        }

        public async Task<string> GenerateAndConsumeCommandsAsync(
     string serialNumber,
     CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);

            var device = await connection.QueryFirstOrDefaultAsync<BiometricDevice>(
                new CommandDefinition(
                    "SELECT * FROM dbo.BiometricDevice WHERE SerialNumber = @SN",
                    new { SN = serialNumber },
                    cancellationToken: cancellationToken));

            if (device is null) return "OK";

            var sb = new System.Text.StringBuilder();

            //  Query device users (Cloud Pull)
            if (device.QueryUsersPending)
            {
                sb.Append($"C:{NewCommandId()}:DATA QUERY USERINFO\n");

                await connection.ExecuteAsync(new CommandDefinition(@"
            UPDATE dbo.BiometricDevice
            SET QueryUsersPending = 0, UpdatedAt = GETDATE()
            WHERE DeviceID = @DeviceId",
                    new { device.DeviceId },
                    cancellationToken: cancellationToken));

                return sb.ToString();
            }

            //  Delete users
            if (device.DeletePending)
            {
                var toDelete = await ResolveEmployeesForPinsAsync(
                    connection, device, device.PendingDeletePins, cancellationToken);

                foreach (var emp in toDelete)
                {
                    var pin = DevicePin(emp);
                    if (pin.Length == 0) continue;
                    sb.Append($"C:{NewCommandId()}:DATA DELETE USERINFO PIN={pin}\n");
                }

                await connection.ExecuteAsync(new CommandDefinition(@"
            UPDATE dbo.BiometricDevice
            SET DeletePending = 0, PendingDeletePins = NULL,
                LastSyncTime = GETDATE(), UpdatedAt = GETDATE()
            WHERE DeviceID = @DeviceId",
                    new { device.DeviceId },
                    cancellationToken: cancellationToken));

                return sb.Length > 0 ? sb.ToString() : "OK";
            }

            //  Push / update users
            if (device.SyncPending)
            {
                var employees = await ResolveEmployeesForPinsAsync(
                    connection, device, device.PendingPushPins, cancellationToken);

                foreach (var emp in employees)
                {
                    var pin = DevicePin(emp);
                    if (pin.Length == 0) continue;

                    var name = SanitizeName(EmployeeDisplayName(emp));
                    sb.Append(
                        $"C:{NewCommandId()}:DATA UPDATE USERINFO " +
                        $"PIN={pin}\tName={name}\tPri=0\tPasswd=\tCard=\tGrp=1\tTZ=0000000100000000\n");
                }

                await connection.ExecuteAsync(new CommandDefinition(@"
            UPDATE dbo.BiometricDevice
            SET SyncPending = 0, PendingPushPins = NULL,
                LastSyncTime = GETDATE(), UpdatedAt = GETDATE()
            WHERE DeviceID = @DeviceId",
                    new { device.DeviceId },
                    cancellationToken: cancellationToken));

                return sb.Length > 0 ? sb.ToString() : "OK";
            }

            return "OK";
        }

        private async Task<List<Employee>> ResolveEmployeesForPinsAsync(
            System.Data.IDbConnection connection,
            BiometricDevice device,
            string? pendingPins,
            CancellationToken cancellationToken)
        {
            const string baseWhere = @"
        FROM dbo.PayrollEmployees
        WHERE CompanyID  = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND ActiveYN = 1
          AND LTRIM(RTRIM(ISNULL(EmployeeID, ''))) <> ''";

            var selectCols = @"
        SELECT
            CompanyID AS CompanyId, DivisionID AS DivisionId, DepartmentID AS DepartmentId,
            EmployeeID AS EmployeeId, EmployeeName, EmployeeFirstname, EmployeeOthername,
            EmployeeBiometricID AS EmployeeBiometricId, ActiveYN";

            if (pendingPins is null)
            {
                var all = await connection.QueryAsync<Employee>(new CommandDefinition(
                    selectCols + baseWhere, new { device.CompanyId, device.DivisionId, device.DepartmentId },
                    cancellationToken: cancellationToken));
                return all.ToList();
            }

            if (pendingPins.Length == 0) return new List<Employee>();

            var pins = pendingPins.Split(',', StringSplitOptions.RemoveEmptyEntries)
                                  .Select(p => p.Trim())
                                  .Where(p => p.Length > 0)
                                  .ToList();

            if (pins.Count == 0) return new List<Employee>();

            var filtered = await connection.QueryAsync<Employee>(new CommandDefinition(
                selectCols + baseWhere + " AND EmployeeID IN @Pins",
                new { device.CompanyId, device.DivisionId, device.DepartmentId, Pins = pins },
                cancellationToken: cancellationToken));

            return filtered.ToList();
        }

        private static string NewCommandId() => Guid.NewGuid().ToString("N")[..12];

        private static string DevicePin(Employee emp)
            => SanitizePin(string.IsNullOrWhiteSpace(emp.EmployeeBiometricId) ? emp.EmployeeId : emp.EmployeeBiometricId);

        public async Task SavePunchAsync(string serialNumber, string pin, DateTime punchTime, string punchState, CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);

            await connection.ExecuteAsync(new CommandDefinition(@"
                INSERT INTO dbo.BiometricPunch (DeviceSerial, Pin, PunchTime, PunchState)
                SELECT @serialNumber, @pin, @punchTime, @punchState
                WHERE NOT EXISTS (SELECT 1 FROM dbo.BiometricPunch
                    WHERE DeviceSerial = @serialNumber AND Pin = @pin AND PunchTime = @punchTime)",
                new { serialNumber, pin, punchTime, punchState },
                cancellationToken: cancellationToken));
        }

        private static string SanitizePin(string? pin)
            => (pin ?? string.Empty).Trim().Replace("\t", "").Replace("\r", "").Replace("\n", "");

        private static string SanitizeName(string? name)
        {
            var s = (name ?? string.Empty).Trim()
                .Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");
            return s.Length > 24 ? s[..24] : s;   // ZKTeco name field limit
        }

        private static string EmployeeDisplayName(Employee emp)
        {
            if (!string.IsNullOrWhiteSpace(emp.EmployeeName)) return emp.EmployeeName;

            var parts = new[] { emp.EmployeeFirstname, emp.EmployeeOthername }
                .Where(x => !string.IsNullOrWhiteSpace(x));
            return string.Join(" ", parts);
        }

        public async Task<IReadOnlyCollection<BiometricDeviceUser>> GetEmployeesForPushAsync(
            string companyId,
            string divisionId,
            string departmentId,
            CancellationToken cancellationToken = default)
        {
            const string sql = @"
        SELECT
            EmployeeID AS BiometricId,
            COALESCE(
                NULLIF(LTRIM(RTRIM(EmployeeName)), ''),
                LTRIM(RTRIM(ISNULL(EmployeeFirstname, '') + ' ' + ISNULL(EmployeeOthername, '')))
            ) AS Name
        FROM dbo.PayrollEmployees
        WHERE CompanyID = @CompanyId
          AND DivisionID = @DivisionId
          AND DepartmentID = @DepartmentId
          AND ActiveYN = 1
          AND LTRIM(RTRIM(ISNULL(EmployeeID, ''))) <> ''";

            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);

            var rows = await connection.QueryAsync<(string BiometricId, string Name)>(
                new CommandDefinition(sql,
                    new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId },
                    cancellationToken: cancellationToken));

            return rows.Select((r, i) => new BiometricDeviceUser
            {
                BiometricId = r.BiometricId,
                Name = SanitizeName(r.Name),
                UserSerialNumber = i + 1,
                IsEnabled = true
            }).ToList();
        }

        public async Task<IReadOnlyCollection<Employee>> GetActiveEmployeesForDeviceAsync(
        string companyId,
        string divisionId,
        string departmentId,
        CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);

            const string sql = @"
            SELECT
                CompanyID AS CompanyId,
                DivisionID AS DivisionId,
                DepartmentID AS DepartmentId,
                EmployeeID AS EmployeeId,
                EmployeeName,
                EmployeeFirstname,
                EmployeeOthername,
                EmployeeDepartmentID AS EmployeeDepartmentId,
                Department,
                DesignationID AS DesignationId,
                BranchCode,
                EmployeeBiometricID AS EmployeeBiometricId,
                ActiveYN
            FROM dbo.PayrollEmployees
            WHERE CompanyID = @CompanyId
              AND DivisionID = @DivisionId
              AND DepartmentID = @DepartmentId
              AND ActiveYN = 1
              AND LTRIM(RTRIM(ISNULL(EmployeeID, ''))) <> ''
            ORDER BY ISNULL(EmployeeName, EmployeeFirstname)";

            var rows = await connection.QueryAsync<Employee>(
                new CommandDefinition(sql,
                    new { CompanyId = companyId, DivisionId = divisionId, DepartmentId = departmentId },
                    cancellationToken: cancellationToken));

            return rows.ToList();
        }

        public async Task<bool> TriggerQueryUsersAsync(
    string serialNumber,
    CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);

            var affected = await connection.ExecuteAsync(new CommandDefinition(@"
        UPDATE dbo.BiometricDevice
        SET QueryUsersPending = 1, UpdatedAt = GETDATE()
        WHERE SerialNumber = @SN",
                new { SN = serialNumber }, cancellationToken: cancellationToken));

            return affected > 0;
        }

        public async Task<IReadOnlyCollection<BiometricDeviceUser>> GetStoredDeviceUsersAsync(
            string serialNumber,
            CancellationToken cancellationToken = default)
        {
            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);

            const string sql = @"
        SELECT
            UserSerialNumber,
            BiometricId,
            Name,
            IsEnabled,
            LastSeenAt
        FROM dbo.BiometricDeviceUsers
        WHERE DeviceSerial = @SN
        ORDER BY UserSerialNumber, BiometricId";

            var rows = await connection.QueryAsync<BiometricDeviceUser>(
                new CommandDefinition(sql, new { SN = serialNumber }, cancellationToken: cancellationToken));

            return rows.ToList();
        }

        public async Task UpsertDeviceUsersAsync(
            string serialNumber,
            IEnumerable<BiometricDeviceUser> users,
            CancellationToken cancellationToken = default)
        {
            var list = users
                .Where(u => !string.IsNullOrWhiteSpace(u.BiometricId))
                .ToList();

            if (list.Count == 0) return;

            using var connection = _sqlConnectionFactory.Create();
            await connection.OpenAsync(cancellationToken);
            using var tx = connection.BeginTransaction();

            try
            {
                foreach (var u in list)
                {
                    await connection.ExecuteAsync(new CommandDefinition(@"
                MERGE dbo.BiometricDeviceUsers AS target
                USING (SELECT @SN AS DeviceSerial, @BiometricId AS BiometricId) AS source
                ON target.DeviceSerial = source.DeviceSerial
                   AND target.BiometricId = source.BiometricId
                WHEN MATCHED THEN
                    UPDATE SET
                        Name = COALESCE(NULLIF(@Name, ''), target.Name),
                        IsEnabled = @IsEnabled,
                        UserSerialNumber = @UserSerialNumber,
                        LastSeenAt = GETDATE()
                WHEN NOT MATCHED THEN
                    INSERT (DeviceSerial, BiometricId, Name, IsEnabled, UserSerialNumber, LastSeenAt)
                    VALUES (@SN, @BiometricId, @Name, @IsEnabled, @UserSerialNumber, GETDATE());",
                        new
                        {
                            SN = serialNumber,
                            u.BiometricId,
                            u.Name,
                            u.IsEnabled,
                            u.UserSerialNumber
                        },
                        tx,
                        cancellationToken: cancellationToken));
                }

                await tx.CommitAsync();
            }
            catch
            {
                await tx.RollbackAsync();
                throw;
            }
        }
    }
}