using Npgsql;
using NpgsqlTypes;
using Sarthi.Constants;
using Sarthi.Models;
using Serthi_Backend.Models;
using System.Security.Cryptography;

namespace Sarthi.Services
{
    public class WorkspaceService
    {
        private readonly NpgsqlDataSource _dataSource;

        public WorkspaceService(NpgsqlDataSource dataSource)
        {
            _dataSource = dataSource;
        }


        public async Task<CreateWorkspaceResponse> WorkspaceServiceAsync(CreateWorkspaceRequest request)
        {
            ArgumentNullException.ThrowIfNull(request);

            var ownerId = Guid.Parse(request.WorkspaceOwner);

            await using var connection = await _dataSource.OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();

            var workspaceSql = $"""
        INSERT INTO "{DatabaseTableNames.Workspaces}"
            ("WorkspaceName", "WorkspaceDescription", "WorkspaceType",
             "WorkspaceOwner", "WorkspacePassword")
        VALUES
            (@workspaceName, @workspaceDescription, @workspaceType,
             @workspaceOwner, @workspacePassword)
        RETURNING "UID";
        """;

            await using var workspaceCommand = new NpgsqlCommand(workspaceSql, connection, transaction);

            workspaceCommand.Parameters.AddWithValue("workspaceName", request.WorkspaceName);
            workspaceCommand.Parameters.AddWithValue("workspaceDescription",
                (object?)request.WorkspaceDescription ?? DBNull.Value);
            workspaceCommand.Parameters.AddWithValue("workspaceType", request.WorkspaceType);
            workspaceCommand.Parameters.Add("workspaceOwner", NpgsqlDbType.Uuid).Value = ownerId;
            workspaceCommand.Parameters.AddWithValue("workspacePassword",
                HashPassword(request.WorkspacePassword ?? string.Empty));

            var workspaceId = (Guid)(await workspaceCommand.ExecuteScalarAsync()
                ?? throw new InvalidOperationException("The workspace could not be created."));

            var memberSql = $"""
        INSERT INTO "{DatabaseTableNames.WorkspaceMembers}"
            ("WorkspaceMemberId", "WorkspaceId", "UserId", "Role", "JoinedOn", "JoinSequence")
        VALUES
            (@workspaceMemberId, @workspaceId, @userId, @role, CURRENT_TIMESTAMP, @joinSequence);
        """;

            await using var memberCommand = new NpgsqlCommand(memberSql, connection, transaction);

            memberCommand.Parameters.Add("workspaceMemberId", NpgsqlDbType.Uuid).Value = Guid.NewGuid();
            memberCommand.Parameters.Add("workspaceId", NpgsqlDbType.Uuid).Value = workspaceId;
            memberCommand.Parameters.Add("userId", NpgsqlDbType.Uuid).Value = ownerId;
            memberCommand.Parameters.AddWithValue("role", "Owner");
            memberCommand.Parameters.AddWithValue("joinSequence", 1L);

            await memberCommand.ExecuteNonQueryAsync();

            await transaction.CommitAsync();

            return new CreateWorkspaceResponse
            {
                WorkspaceName = request.WorkspaceName,
                WorkspaceDescription = request.WorkspaceDescription,
                WorkspaceType = request.WorkspaceType,
                WorkspaceOwner = request.WorkspaceOwner
            };
        }


        private static string HashPassword(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var hash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                100_000,
                HashAlgorithmName.SHA256,
                32);

            return $"{Convert.ToBase64String(salt)}.{Convert.ToBase64String(hash)}";
        }

        public async Task<List<GetWorkspaceResponse>> GetWorkspacesAsync(GetWorkspaceRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var sql = $"""
    SELECT "UID", "WorkspaceName", "WorkspaceDescription", "WorkspaceType", "WorkspaceOwner", "CreatedOn"
    FROM "{DatabaseTableNames.Workspaces}"
    WHERE "WorkspaceOwner" = @workspaceOwner;
    """;

            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.Add("WorkspaceOwner", NpgsqlDbType.Uuid).Value = Guid.Parse(request.WorkspaceOwner);

            var workspaces = new List<GetWorkspaceResponse>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                workspaces.Add(new GetWorkspaceResponse
                {
                    WorkspaceName = reader.GetString(reader.GetOrdinal("WorkspaceName")),
                    WorkspaceDescription = reader.GetString(reader.GetOrdinal("WorkspaceDescription")),
                    WorkspaceType = reader.GetInt32(reader.GetOrdinal("WorkspaceType")),
                    CreatedOn = reader.GetDateTime(reader.GetOrdinal("CreatedOn"))
                });
            }

            return workspaces;
        }

        public async Task<UpdateWorkspaceResponse> UpdateWorkspaceAsync(UpdateWorkspaceRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var sql = $"UPDATE \"{DatabaseTableNames.Workspaces}\" SET \"WorkspaceName\" = @workspaceName, \"WorkspaceDescription\" = @workspaceDescription, \"WorkspaceType\" = @workspaceType WHERE \"UID\" = @workspaceId";
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.Add("WorkspaceId", NpgsqlDbType.Uuid).Value = Guid.Parse(request.WorkspaceId);
            command.Parameters.Add("WorkspaceName", NpgsqlDbType.Varchar).Value = request.WorkspaceName;
            command.Parameters.Add("WorkspaceDescription", NpgsqlDbType.Varchar).Value = request.WorkspaceDescription;
            command.Parameters.Add("WorkspaceType", NpgsqlDbType.Integer).Value = request.WorkspaceType;

            await command.ExecuteNonQueryAsync();
            return new UpdateWorkspaceResponse
            {
                WorkspaceId = request.WorkspaceId,
                WorkspaceName = request.WorkspaceName,
                WorkspaceDescription = request.WorkspaceDescription,
                WorkspaceType = request.WorkspaceType
            };
        }

        public async Task<DeleteWorkspaceResponse> DeleteWorkspaceAsync(DeleteWorkspaceRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var sql = $"DELETE FROM \"{DatabaseTableNames.Workspaces}\" WHERE \"UID\" = @workspaceId";
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.Add("WorkspaceId", NpgsqlDbType.Uuid).Value = Guid.Parse(request.WorkspaceId);
            var rowsAffected = await command.ExecuteNonQueryAsync();
            return new DeleteWorkspaceResponse
            {
                WorkspaceId = request.WorkspaceId,
                IsDeleted = rowsAffected > 0
            };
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
