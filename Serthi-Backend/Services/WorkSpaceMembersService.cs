using Npgsql;
using NpgsqlTypes;
using Sarthi.Constants;
using Sarthi.Models;
using Serthi_Backend.Models;
using System.Security.Cryptography;

namespace Sarthi.Services
{
    public class WorkspaceMembersService
    {
        private readonly NpgsqlDataSource _dataSource;

        public WorkspaceMembersService(NpgsqlDataSource dataSource)
        {
            _dataSource = dataSource;
        }


        public async Task<AddWorkspaceMemberResponse> AddWorkspaceMemberAsync(AddWorkspaceMemberRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            if (!Guid.TryParse(request.WorkspaceId, out var workspaceId))
                throw new ArgumentException("Invalid workspace ID.");

            if (!Guid.TryParse(request.UserId, out var userId))
                throw new ArgumentException("Invalid user ID.");

            await using var connection = await _dataSource.OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();

            // 1. Check workspace existence and lock workspace row
            var workspaceExistSql = $"""
SELECT "UID"
FROM "{DatabaseTableNames.Workspaces}"
WHERE "UID" = @workspaceId
FOR UPDATE;
""";

            await using var workspaceExistCommand =
                new NpgsqlCommand(workspaceExistSql, connection, transaction);

            workspaceExistCommand.Parameters.Add("workspaceId", NpgsqlDbType.Uuid)
                .Value = workspaceId;

            var workspaceExistResult =
                await workspaceExistCommand.ExecuteScalarAsync();

            if (workspaceExistResult == null)
            {
                throw new InvalidOperationException("The workspace does not exist.");
            }

            // 2. Check user existence
            var userExistSql = $"""
SELECT "UID"
FROM "{DatabaseTableNames.Users}"
WHERE "UID" = @userId;
""";

            await using var userExistCommand =
                new NpgsqlCommand(userExistSql, connection, transaction);

            userExistCommand.Parameters.Add("userId", NpgsqlDbType.Uuid)
                .Value = userId;

            var userExistResult =
                await userExistCommand.ExecuteScalarAsync();

            if (userExistResult == null)
            {
                throw new InvalidOperationException("The user does not exist.");
            }

            // 3. Check whether user is already a member
            var memberExistSql = $"""
SELECT EXISTS
(
    SELECT 1
    FROM "{DatabaseTableNames.WorkspaceMembers}"
    WHERE "WorkspaceId" = @workspaceId
      AND "UID" = @userId
);
""";

            await using var memberExistCommand =
                new NpgsqlCommand(memberExistSql, connection, transaction);

            memberExistCommand.Parameters.Add("workspaceId", NpgsqlDbType.Uuid)
                .Value = workspaceId;

            memberExistCommand.Parameters.Add("userId", NpgsqlDbType.Uuid)
                .Value = userId;

            var memberExists =
                (bool)(await memberExistCommand.ExecuteScalarAsync() ?? false);

            if (memberExists)
            {
                throw new InvalidOperationException(
                    "The user is already a member of this workspace.");
            }

            // 4. Get next JoinSequence
            var sequenceSql = $"""
SELECT COALESCE(MAX("JoinSequence"), 0) + 1
FROM "{DatabaseTableNames.WorkspaceMembers}"
WHERE "WorkspaceId" = @workspaceId;
""";

            await using var sequenceCommand =
                new NpgsqlCommand(sequenceSql, connection, transaction);

            sequenceCommand.Parameters.Add("workspaceId", NpgsqlDbType.Uuid)
                .Value = workspaceId;

            var joinSequence =
                (long)(await sequenceCommand.ExecuteScalarAsync())!;

            // 5. Insert member
            var memberSql = $"""
INSERT INTO "{DatabaseTableNames.WorkspaceMembers}"
    ("WorkspaceMemberId", "WorkspaceId", "UID", "Role", "JoinedOn", "JoinSequence")
VALUES
    (@workspaceMemberId, @workspaceId, @userId, @role, CURRENT_TIMESTAMP, @joinSequence);
""";

            await using var memberCommand =
                new NpgsqlCommand(memberSql, connection, transaction);

            memberCommand.Parameters.Add("workspaceMemberId", NpgsqlDbType.Uuid)
                .Value = Guid.NewGuid();

            memberCommand.Parameters.Add("workspaceId", NpgsqlDbType.Uuid)
                .Value = workspaceId;

            memberCommand.Parameters.Add("userId", NpgsqlDbType.Uuid)
                .Value = userId;

            memberCommand.Parameters.Add("role", NpgsqlDbType.Varchar)
                .Value = "Member";

            memberCommand.Parameters.Add("joinSequence", NpgsqlDbType.Bigint)
                .Value = joinSequence;

            await memberCommand.ExecuteNonQueryAsync();

            await transaction.CommitAsync();

            return new AddWorkspaceMemberResponse
            {
                IsSuccess = true,
                Message = "Workspace member added successfully."
            };
        }

        public async Task<List<WorkspaceMembers>> GetWorkspaceMembersAsync(Guid workspaceId)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var sql = $"""
SELECT 
    wm."UID",
    wm."Role",
    wm."JoinedOn",
    wm."JoinSequence",
    u."Name"
FROM "{DatabaseTableNames.WorkspaceMembers}" wm
INNER JOIN "{DatabaseTableNames.Users}" u
    ON wm."UID" = u."UserId"
WHERE wm."WorkspaceId" = @workspaceId
ORDER BY wm."JoinSequence"
""";

            await using var command = new NpgsqlCommand(sql, connection);

            command.Parameters.Add("workspaceId", NpgsqlDbType.Uuid).Value = workspaceId;

            var members = new List<WorkspaceMembers>();
            await using var reader = await command.ExecuteReaderAsync();

            while (await reader.ReadAsync())
            {
                var member = new WorkspaceMembers
                {
                    UserName = reader.GetString(4),
                    WorkspaceId = workspaceId,
                    UserId = reader.GetGuid(0),
                    Role = reader.GetString(1),
                    JoinedOn = reader.GetDateTime(2),
                    JoinSequence = reader.GetInt64(3)
                };
                members.Add(member);
            }
            return members;
        }


        private static bool VerifyPassword(string password, string storedPasswordHash)
        {
            var parts = storedPasswordHash.Split('.', 2);
            if (parts.Length != 2)
            {
                return false;
            }

            try
            {
                var salt = Convert.FromBase64String(parts[0]);
                var expectedHash = Convert.FromBase64String(parts[1]);
                var actualHash = Rfc2898DeriveBytes.Pbkdf2(
                    password,
                    salt,
                    100_000,
                    HashAlgorithmName.SHA256,
                    expectedHash.Length);

                return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
            }
            catch (FormatException)
            {
                return false;
            }
        }
    }
}
