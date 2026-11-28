using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Sarthi.Models;
using Sarthi.Services;
using Serthi_Backend.Models;
//using Serthi_Backend.Services;

namespace Sarthi.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class TaskController : ControllerBase
    {
        private readonly TaskService _taskService;

        public TaskController(TaskService taskService)
        {
            _taskService = taskService;
        }

        [Authorize]
        [HttpPost("CreateTask")]
        public async Task<IActionResult> CreateTask([FromBody] CreateTaskRequest request)
        {
            CreateTaskResponse response = new CreateTaskResponse();
            if (ValidateCreateTaskRequest(request))
            {
                return BadRequest(response);
            }

            try
            {
                response = await _taskService.CreateTaskAsync(request);
                return Ok(response);
            }
            catch
            {
                return StatusCode(500, "An error occurred while creating the task.");
            }
        }

        [Authorize]
        [HttpPost("UpdateTask")]
        public async Task<IActionResult> UpdateTask([FromBody] UpdateTaskRequest request)
        {
            UpdateTaskResponse response = new UpdateTaskResponse();
            if (string.IsNullOrEmpty(request.TaskId) || string.IsNullOrEmpty(request.WorkspaceId))
            {
                return BadRequest(response);
            }

            try
            {
                response = await _taskService.UpdateTaskAsync(request);
                return Ok(response);
            }
            catch
            {
                return StatusCode(500, "An error occurred while updating the task.");
            }
        }

        [Authorize]
        [HttpGet("GetAllTasksByWorkspaceId/{workspaceId}")]
        public async Task<IActionResult> GetAllTasksByWorkspaceId(string workspaceId)
        {
            try
            {
                var tasks = await _taskService.GetAllTasksByWorkspaceIdAsync(workspaceId);
                return Ok(tasks);
            }
            catch
            {
                return StatusCode(500, "An error occurred while fetching tasks.");
            }
        }

        [Authorize]
        [HttpGet("GetTaskById/{taskId}")]
        public async Task<IActionResult> GetTaskById(string taskId)
        {
            try
            {
                var task = await _taskService.GetTaskByIdAsync(taskId);
                if (task == null)
                {
                    return NotFound("Task not found.");
                }
                return Ok(task);
            }
            catch
            {
                return StatusCode(500, "An error occurred while fetching the task.");
            }
        }

        [Authorize]
        [HttpGet("GetAllTasksByUserId/{userId}")]
        public async Task<IActionResult> GetAllTasksByUserId(string userId)
        {
            try
            {
                var tasks = await _taskService.GetAllTasksByUserIdAsync(userId);
                return Ok(tasks);
            }
            catch
            {
                return StatusCode(500, "An error occurred while fetching tasks.");
            }
        }

        [Authorize]
        [HttpPost("AddComment")]
        public async Task<IActionResult> AddComment([FromBody] AddCommentRequest request)
        {
            try
            {
                var comment = await _taskService.AddCommentAsync(request);
                return Ok(comment);
            }
            catch
            {
                return StatusCode(500, "An error occurred while adding the comment.");
            }
        }

        private bool ValidateCreateTaskRequest(CreateTaskRequest request)
        {
            if (request is null ||
                !Guid.TryParse(request.WorkspaceId, out _) ||
                !Guid.TryParse(request.AssignedToUserId, out _))
            {
                return true;
            }

            return false;
        }
    }
}
