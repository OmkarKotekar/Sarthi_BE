using Npgsql;
using NpgsqlTypes;
using Sarthi.Constants;
using Sarthi.Models;
using Serthi_Backend.Models;
using System.Security.Cryptography;

namespace Sarthi.Services
{
    public class TaskService
    {
        private readonly NpgsqlDataSource _dataSource;

        public TaskService(NpgsqlDataSource dataSource)
        {
            _dataSource = dataSource;
        }


        public async Task<CreateTaskResponse> CreateTaskAsync(CreateTaskRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            CreateTaskResponse response = new CreateTaskResponse();

            var taskId = Guid.NewGuid().ToString();

            var taskNumber = await GetNextTaskNumberAsync(request.WorkspaceId);
            var assignedUserExists = await IsUserMemberOfWorkspaceAsync(request.WorkspaceId, request.AssignedToUserId);
            if (!assignedUserExists)
            {
                throw new InvalidOperationException("Assigned user is not a member of the workspace.");
            }

            var query = $"INSERT INTO {DatabaseTableNames.Tasks} (TaskId, WorkSpaceId, TaskNumber, TaskName, TaskDescription, CreatedBy, AssignedTo, Priority, DueOn, IsRecurring, Status) VALUES (@TaskId, @WorkSpaceId, @TaskNumber, @TaskName, @TaskDescription, @CreatedBy, @AssignedTo, @Priority, @DueOn, @IsRecurring, @Status)";
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, taskId);
            command.Parameters.AddWithValue("@WorkSpaceId", NpgsqlDbType.Varchar, request.WorkspaceId);
            command.Parameters.AddWithValue("@TaskNumber", NpgsqlDbType.Integer, int.Parse(taskNumber));
            command.Parameters.AddWithValue("@TaskName", NpgsqlDbType.Varchar, request.TaskName);
            command.Parameters.AddWithValue("@TaskDescription", NpgsqlDbType.Varchar, request.Description);
            command.Parameters.AddWithValue("@CreatedBy", NpgsqlDbType.Varchar, request.CreatedByUserId);
            command.Parameters.AddWithValue("@AssignedTo", NpgsqlDbType.Varchar, request.AssignedToUserId);
            command.Parameters.AddWithValue("@Priority", NpgsqlDbType.Varchar, request.Priority);
            command.Parameters.AddWithValue("@DueOn", NpgsqlDbType.Date, request.DueDate);
            command.Parameters.AddWithValue("@IsRecurring", NpgsqlDbType.Boolean, request.IsRecurring);
            command.Parameters.AddWithValue("@Status", NpgsqlDbType.Varchar, "Open");

            var result = await command.ExecuteNonQueryAsync();
            
            if (result > 0)
            {
                var insertStatusHistoryQuery = $"INSERT INTO {DatabaseTableNames.TaskStatusHistory} (TaskStatusHistoryId, TaskId, OldStatus, NewStatus, ChangedBy, ChangedOn) VALUES (@TaskStatusHistoryId, @TaskId, @OldStatus, @NewStatus, @ChangedBy, @ChangedOn)";
                await using var insertStatusHistoryCommand = new NpgsqlCommand(insertStatusHistoryQuery, connection);
                insertStatusHistoryCommand.Parameters.AddWithValue("@TaskStatusHistoryId", NpgsqlDbType.Varchar, Guid.NewGuid().ToString());
                insertStatusHistoryCommand.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, taskId);
                insertStatusHistoryCommand.Parameters.AddWithValue("@OldStatus", NpgsqlDbType.Varchar, DBNull.Value);
                insertStatusHistoryCommand.Parameters.AddWithValue("@NewStatus", NpgsqlDbType.Varchar, "Open");
                insertStatusHistoryCommand.Parameters.AddWithValue("@ChangedBy", NpgsqlDbType.Varchar, request.CreatedByUserId);
                insertStatusHistoryCommand.Parameters.AddWithValue("@ChangedOn", NpgsqlDbType.Timestamp, DateTime.UtcNow);
                await insertStatusHistoryCommand.ExecuteNonQueryAsync();

                response.TaskId = taskId;
            }
            else
            {
                throw new InvalidOperationException("Failed to create the task.");
            }
            return response;
        }

        public async Task<UpdateTaskResponse> UpdateTaskAsync(UpdateTaskRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            UpdateTaskResponse response = new UpdateTaskResponse();

            if (!string.IsNullOrEmpty(request.AssignedToUserId))
            {
                var assignedUserExists = await IsUserMemberOfWorkspaceAsync(request.WorkspaceId, request.AssignedToUserId);
                if (!assignedUserExists)
                {
                    throw new InvalidOperationException("The specified user is not a member of the workspace.");
                }
            }

            var existingTaskQuery = $"SELECT COUNT(*) FROM {DatabaseTableNames.Tasks} WHERE TaskId = @TaskId AND WorkSpaceId = @WorkSpaceId";
            await using var existingTaskCommand = new NpgsqlCommand(existingTaskQuery, connection);
            existingTaskCommand.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, request.TaskId);
            existingTaskCommand.Parameters.AddWithValue("@WorkSpaceId", NpgsqlDbType.Varchar, request.WorkspaceId);
            var existingTaskCount = await existingTaskCommand.ExecuteScalarAsync();

            if (existingTaskCount == null || Convert.ToInt32(existingTaskCount) == 0)
            {
                throw new InvalidOperationException("The specified task does not exist in this workspace.");
            }

            var existingTaskStatusQuery = $"SELECT NewStatus FROM {DatabaseTableNames.TaskStatusHistory} WHERE TaskId = @TaskId ORDER BY UpdatedOn DESC LIMIT 1";
            await using var existingTaskStatusCommand = new NpgsqlCommand(existingTaskStatusQuery, connection);
            existingTaskStatusCommand.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, request.TaskId);
            var existingTaskStatus = await existingTaskStatusCommand.ExecuteScalarAsync();

            if (existingTaskStatus != null && existingTaskStatus.ToString() == "Completed" && request.Status != "Completed")
            {
                throw new InvalidOperationException("Cannot change the status of a completed task to a non-completed status.");
            }

            if (request.Status != existingTaskStatus?.ToString())
            {
                var insertStatusHistoryQuery = $"INSERT INTO {DatabaseTableNames.TaskStatusHistory} (TaskId, OldStatus, NewStatus, ChangedBy, ChangedOn, Comment) VALUES (@TaskId, @OldStatus, @NewStatus, @ChangedBy, @ChangedOn, @Comment)";
                await using var insertStatusHistoryCommand = new NpgsqlCommand(insertStatusHistoryQuery, connection);
                insertStatusHistoryCommand.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, request.TaskId);
                insertStatusHistoryCommand.Parameters.AddWithValue("@OldStatus", NpgsqlDbType.Varchar, (object?)existingTaskStatus?.ToString() ?? DBNull.Value);
                insertStatusHistoryCommand.Parameters.AddWithValue("@NewStatus", NpgsqlDbType.Varchar, request.Status);
                insertStatusHistoryCommand.Parameters.AddWithValue("@ChangedBy", NpgsqlDbType.Varchar, request.ChangedBy);
                insertStatusHistoryCommand.Parameters.AddWithValue("@ChangedOn", NpgsqlDbType.Timestamp, DateTime.UtcNow);
                insertStatusHistoryCommand.Parameters.AddWithValue("@Comment", NpgsqlDbType.Varchar, (object?)request.Comment ?? DBNull.Value);
                await insertStatusHistoryCommand.ExecuteNonQueryAsync();
            }

            var query = $"UPDATE {DatabaseTableNames.Tasks} SET TaskName = @TaskName, TaskDescription = @TaskDescription, DueOn = @DueOn, AssignedTo = @AssignedTo, Priority = @Priority, IsRecurring = @IsRecurring, Status = @Status WHERE TaskId = @TaskId AND WorkSpaceId = @WorkSpaceId";
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, request.TaskId);
            command.Parameters.AddWithValue("@WorkSpaceId", NpgsqlDbType.Varchar, request.WorkspaceId);
            command.Parameters.AddWithValue("@TaskName", NpgsqlDbType.Varchar, (object?)request.TaskName ?? DBNull.Value);
            command.Parameters.AddWithValue("@TaskDescription", NpgsqlDbType.Varchar, (object?)request.Description ?? DBNull.Value);
            command.Parameters.AddWithValue("@DueOn", NpgsqlDbType.Date, request.DueDate);
            command.Parameters.AddWithValue("@AssignedTo", NpgsqlDbType.Varchar, (object?)request.AssignedToUserId ?? DBNull.Value);
            command.Parameters.AddWithValue("@Priority", NpgsqlDbType.Varchar, (object?)request.Priority ?? DBNull.Value);
            command.Parameters.AddWithValue("@IsRecurring", NpgsqlDbType.Boolean, (object?)request.IsRecurring ?? DBNull.Value);
            command.Parameters.AddWithValue("@Status", NpgsqlDbType.Varchar, (object?)request.Status ?? DBNull.Value);
            var result = await command.ExecuteNonQueryAsync();
            if (result > 0)
            {
                response.IsSuccess = true;
                response.Message = "Task updated successfully.";
            }
            else
            {
                response.IsSuccess = false;
                response.Message = "Failed to update the task.";
            }
            return response;
        }

        public async Task<List<Tasks>> GetAllTasksByWorkspaceIdAsync(string workspaceId)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var query = $"SELECT * FROM {DatabaseTableNames.Tasks} WHERE WorkSpaceId = @WorkSpaceId";
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@WorkSpaceId", NpgsqlDbType.Varchar, workspaceId);
            var tasks = new List<Tasks>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tasks.Add(new Tasks
                {
                    TaskId = reader["TaskId"].ToString() ?? string.Empty,
                    TaskNumber = reader["TaskNumber"].ToString() ?? string.Empty,
                    TaskName = reader["TaskName"].ToString() ?? string.Empty,
                    TaskDescription = reader["TaskDescription"].ToString() ?? string.Empty,
                    DueOn = reader.GetDateTime(reader.GetOrdinal("DueOn")),
                    CreatedBy = reader["CreatedBy"].ToString() ?? string.Empty,
                    AssignedTo = reader["AssignedTo"].ToString() ?? string.Empty,
                    Priority = reader["Priority"].ToString() ?? string.Empty,
                    IsRecurring = reader.GetBoolean(reader.GetOrdinal("IsRecurring")),
                    Status = reader["Status"].ToString() ?? string.Empty,
                    IsCompleted = reader.GetBoolean(reader.GetOrdinal("IsCompleted")),
                    CreatedOn = reader.GetDateTime(reader.GetOrdinal("CreatedOn")),
                    UpdatedOn = reader.GetDateTime(reader.GetOrdinal("UpdatedOn"))
                });
            }
            return tasks;
        }

        public async Task<Tasks?> GetTaskByIdAsync(string taskId)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var query = $"SELECT * FROM {DatabaseTableNames.Tasks} WHERE TaskId = @TaskId";
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, taskId);
            await using var reader = await command.ExecuteReaderAsync();
            if (await reader.ReadAsync())
            {
                return new Tasks
                {
                    TaskId = reader["TaskId"].ToString() ?? string.Empty,
                    TaskNumber = reader["TaskNumber"].ToString() ?? string.Empty,
                    TaskName = reader["TaskName"].ToString() ?? string.Empty,
                    TaskDescription = reader["TaskDescription"].ToString() ?? string.Empty,
                    DueOn = reader.GetDateTime(reader.GetOrdinal("DueOn")),
                    CreatedBy = reader["CreatedBy"].ToString() ?? string.Empty,
                    AssignedTo = reader["AssignedTo"].ToString() ?? string.Empty,
                    Priority = reader["Priority"].ToString() ?? string.Empty,
                    IsRecurring = reader.GetBoolean(reader.GetOrdinal("IsRecurring")),
                    Status = reader["Status"].ToString() ?? string.Empty,
                    IsCompleted = reader.GetBoolean(reader.GetOrdinal("IsCompleted")),
                    CreatedOn = reader.GetDateTime(reader.GetOrdinal("CreatedOn")),
                    UpdatedOn = reader.GetDateTime(reader.GetOrdinal("UpdatedOn"))
                };
            }
            return null;
        }
        //WorkspaceId issue to be decided in below method
        public async Task<List<Tasks>> GetAllTasksByUserIdAsync(string userId)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var query = $"SELECT * FROM {DatabaseTableNames.Tasks} WHERE AssignedTo = @UserId";
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@UserId", NpgsqlDbType.Varchar, userId);
            var tasks = new List<Tasks>();
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tasks.Add(new Tasks
                {
                    TaskId = reader["TaskId"].ToString() ?? string.Empty,
                    TaskNumber = reader["TaskNumber"].ToString() ?? string.Empty,
                    TaskName = reader["TaskName"].ToString() ?? string.Empty,
                    TaskDescription = reader["TaskDescription"].ToString() ?? string.Empty,
                    DueOn = reader.GetDateTime(reader.GetOrdinal("DueOn")),
                    CreatedBy = reader["CreatedBy"].ToString() ?? string.Empty,
                    AssignedTo = reader["AssignedTo"].ToString() ?? string.Empty,
                    Priority = reader["Priority"].ToString() ?? string.Empty,
                    IsRecurring = reader.GetBoolean(reader.GetOrdinal("IsRecurring")),
                    Status = reader["Status"].ToString() ?? string.Empty,
                    IsCompleted = reader.GetBoolean(reader.GetOrdinal("IsCompleted")),
                    CreatedOn = reader.GetDateTime(reader.GetOrdinal("CreatedOn")),
                    UpdatedOn = reader.GetDateTime(reader.GetOrdinal("UpdatedOn"))
                });
            }
            return tasks;
        }

        public async Task<AddCommentResponse> AddCommentAsync(AddCommentRequest request)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var query = $"INSERT INTO {DatabaseTableNames.TaskComments} (TaskCommentId, TaskId, Comment, CommentedBy, CreatedOn) VALUES (@TaskCommentId, @TaskId, @Comment, @CommentedBy, @CreatedOn)";
            var taskCommentId = Guid.NewGuid().ToString();
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@TaskCommentId", NpgsqlDbType.Varchar, taskCommentId);
            command.Parameters.AddWithValue("@TaskId", NpgsqlDbType.Varchar, request.TaskId);
            command.Parameters.AddWithValue("@Comment", NpgsqlDbType.Varchar, request.Comment);
            command.Parameters.AddWithValue("@CommentedBy", NpgsqlDbType.Varchar, request.UserId);
            command.Parameters.AddWithValue("@CreatedOn", NpgsqlDbType.Timestamp, DateTime.UtcNow);
            await command.ExecuteNonQueryAsync();
            return new AddCommentResponse
            {
                IsSuccess = true,
                Message = "Comment added successfully."
            };
        }

        private async Task<string> GetNextTaskNumberAsync(string workspaceId)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var query = $"SELECT COALESCE(MAX(TaskNumber), 0) + 1 FROM {DatabaseTableNames.Tasks} WHERE WorkSpaceId = @WorkSpaceId";
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@WorkSpaceId", NpgsqlDbType.Varchar, workspaceId);
            var result = await command.ExecuteScalarAsync();
            return result?.ToString() ?? "0";
        }

        private async Task<bool> IsUserMemberOfWorkspaceAsync(string workspaceId, string userId)
        {
            await using var connection = await _dataSource.OpenConnectionAsync();
            var query = $"SELECT COUNT(*) FROM {DatabaseTableNames.WorkspaceMembers} WHERE WorkspaceId = @WorkSpaceId AND UserId = @UserId";
            await using var command = new NpgsqlCommand(query, connection);
            command.Parameters.AddWithValue("@WorkSpaceId", NpgsqlDbType.Varchar, workspaceId);
            command.Parameters.AddWithValue("@UserId", NpgsqlDbType.Varchar, userId);
            var result = await command.ExecuteScalarAsync();
            return Convert.ToInt32(result) > 0;
        }
    }
}
