using Sarthi.Models;
using Sarthi.Constants;
using Npgsql;
using System.Security.Cryptography;

namespace Sarthi.Services
{
    public class AuthService
    {
        private readonly NpgsqlDataSource _dataSource;
        private readonly JwtTokenService _jwtTokenService;

        public AuthService(NpgsqlDataSource dataSource, JwtTokenService jwtTokenService)
        {
            _dataSource = dataSource;
            _jwtTokenService = jwtTokenService;
        }

        public async Task<RegisterResponse> RegisterServiceAsync(RegisterRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            await using var transaction = await connection.BeginTransactionAsync();
            var sql = $"""
                INSERT INTO "{DatabaseTableNames.Users}" ("Username", "Email", "Mobile", "PasswordHash", "ProfilePicture")
                VALUES (@name, @email, @mobile, @passwordHash, @profilePicture)
                RETURNING "UID", "PlanType";
                """;

            await using var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("name", request.Name);
            command.Parameters.AddWithValue("email", request.Email);
            command.Parameters.AddWithValue("mobile", request.Mobile);
            command.Parameters.AddWithValue("passwordHash", HashPassword(request.Password));
            command.Parameters.AddWithValue("profilePicture", (object?)request.ProfilePicture ?? DBNull.Value);

            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException("The user could not be registered.");
            }

            var userId = reader.GetGuid(0);
            var planType = reader.GetString(1);
            await reader.DisposeAsync();

            var workspaceSql = $"""
                INSERT INTO "{DatabaseTableNames.Workspaces}"
                    ("WorkspaceName", "WorkspaceDescription", "WorkspaceType", "WorkspaceOwner", "WorkspacePassword")
                VALUES
                    (@workspaceName, @workspaceDescription, @workspaceType, @workspaceOwner, @workspacePassword)
                RETURNING "UID";
                """;

            await using var workspaceCommand = new NpgsqlCommand(workspaceSql, connection, transaction);
            workspaceCommand.Parameters.AddWithValue("workspaceName", $"{request.Name}'s Personal Workspace");
            workspaceCommand.Parameters.AddWithValue("workspaceDescription", "Personal workspace");
            workspaceCommand.Parameters.AddWithValue("workspaceType", 1);
            workspaceCommand.Parameters.Add("workspaceOwner", NpgsqlTypes.NpgsqlDbType.Uuid).Value = userId;
            workspaceCommand.Parameters.AddWithValue("workspacePassword", HashPassword(string.Empty));

            var workspaceId = (Guid)(await workspaceCommand.ExecuteScalarAsync()
                ?? throw new InvalidOperationException("The personal workspace could not be created."));

            var memberSql = $"""
                INSERT INTO "{DatabaseTableNames.WorkspaceMembers}"
                    ("WorkspaceMemberId", "WorkspaceId", "UID", "Role", "JoinedOn", "JoinSequence")
                VALUES
                    (@workspaceMemberId, @workspaceId, @userId, @role, CURRENT_TIMESTAMP, @joinSequence);
                """;

            await using var memberCommand = new NpgsqlCommand(memberSql, connection, transaction);
            memberCommand.Parameters.Add("workspaceMemberId", NpgsqlTypes.NpgsqlDbType.Uuid).Value = Guid.NewGuid();
            memberCommand.Parameters.Add("workspaceId", NpgsqlTypes.NpgsqlDbType.Uuid).Value = workspaceId;
            memberCommand.Parameters.Add("userId", NpgsqlTypes.NpgsqlDbType.Uuid).Value = userId;
            memberCommand.Parameters.AddWithValue("role", "Owner");
            memberCommand.Parameters.AddWithValue("joinSequence", 1L);

            await memberCommand.ExecuteNonQueryAsync();
            await transaction.CommitAsync();

            return new RegisterResponse
            {
                Name = request.Name,
                ProfilePicture = request.ProfilePicture ?? string.Empty,
                Token = _jwtTokenService.GenerateAccessToken(
                    userId,
                    request.Name,
                    request.Email,
                    request.Mobile,
                    planType),
                PlanType = planType,
                UserPermissions = Array.Empty<string>()
            };
        }

        public async Task<LoginResponse> LoginServiceAsync(LoginRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var sql = $"""
                SELECT "UID", "Username", "Email", "Mobile", "PasswordHash", "ProfilePicture", "PlanType"
                FROM "{DatabaseTableNames.Users}"
                WHERE "Username" = @userName OR "Email" = @email OR "Mobile" = @mobile;
                """;
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("userName", (object?)request.UserName ?? DBNull.Value);
            command.Parameters.AddWithValue("email", (object?)request.Email ?? DBNull.Value);
            command.Parameters.AddWithValue("mobile", (object?)request.Mobile ?? DBNull.Value);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync() || !VerifyPassword(request.Password, reader.GetString(4)))
            {
                throw new InvalidOperationException("Invalid credentials.");
            }
            var userId = reader.GetGuid(0);
            var name = reader.GetString(1);
            var email = reader.GetString(2);
            var mobile = reader.GetString(3);
            var passwordHash = reader.GetString(4);
            var profilePicture = reader.IsDBNull(5) ? string.Empty : reader.GetString(5);
            var planType = reader.GetString(6);
            return new LoginResponse
            {
                Name = name,
                ProfilePicture = profilePicture,
                Token = _jwtTokenService.GenerateAccessToken(
                    userId,
                    name,
                    email,
                    mobile,
                    planType),
                PlanType = planType,
                UserPermissions = Array.Empty<string>()
            };
        }

        public async Task<bool> UserExist(RegisterRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var sql = $"""
                SELECT COUNT(*) FROM "{DatabaseTableNames.Users}" WHERE "Email" = @Email AND "Mobile" = @Mobile;
                """;
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("Email", request.Email);
            command.Parameters.AddWithValue("Mobile", request.Mobile);
            var count = (long)await command.ExecuteScalarAsync();
            return count > 0;

        }

        public async Task<ProfileResponse> GetProfileAsync(Guid userId)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var sql = $"""
                SELECT "Username", "Email", "Mobile", "ProfilePicture", "PlanType"
                FROM "{DatabaseTableNames.Users}"
                WHERE "UID" = @userId;
                """;
            await using var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("userId", userId);
            await using var reader = await command.ExecuteReaderAsync();
            if (!await reader.ReadAsync())
            {
                throw new InvalidOperationException("User not found.");
            }
            return new ProfileResponse
            {
                Name = reader.GetString(0),
                Email = reader.GetString(1),
                Mobile = reader.GetString(2),
                ProfilePicture = reader.IsDBNull(3) ? string.Empty : reader.GetString(3),
                PlanType = reader.GetString(4),
                UserPermissions = Array.Empty<string>(),
                UserId = userId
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
