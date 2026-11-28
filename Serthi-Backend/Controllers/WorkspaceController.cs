using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using Sarthi.Models;
using Sarthi.Services;
using Serthi_Backend.Models;

namespace Sarthi.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class WorkspaceController : ControllerBase
    {
        private readonly WorkspaceService _workspaceService;

        public WorkspaceController(WorkspaceService workspaceService)
        {
            _workspaceService = workspaceService;
        }

        [Authorize]
        [HttpPost("CreateWorkspace")]
        public async Task<IActionResult> CreateWorkspace([FromBody] CreateWorkspaceRequest request)
        {
            CreateWorkspaceResponse response = new CreateWorkspaceResponse();
            if (ValidateCreateWorkspaceRequest(request))
            {
                return BadRequest(response);
            }

            try
            {
                response = await _workspaceService.WorkspaceServiceAsync(request);
                return Ok(response);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return Conflict("A workspace by this user already exists.");
            }
        }

        [Authorize]
        [HttpPost("GetWorkspaces")]
        public async Task<IActionResult> GetWorkspaces([FromBody] GetWorkspaceRequest request)
        {
            if (request is null || !Guid.TryParse(request.WorkspaceOwner, out _))
            {
                return BadRequest("Invalid request.");
            }
            var workspaces = await _workspaceService.GetWorkspacesAsync(request);
            return Ok(workspaces);
        }

        [Authorize]
        [HttpPut("UpdateWorkspace")]
        public async Task<IActionResult> UpdateWorkspace([FromBody] UpdateWorkspaceRequest request)
        {
            if (request is null || !Guid.TryParse(request.WorkspaceId, out _))
            {
                return BadRequest("Invalid request.");
            }
            var workspace = await _workspaceService.UpdateWorkspaceAsync(request);
            return Ok(workspace);
        }

        [Authorize]
        [HttpDelete("DeleteWorkspace")]
        public async Task<IActionResult> DeleteWorkspace([FromBody] DeleteWorkspaceRequest request)
        {
            if (request is null || !Guid.TryParse(request.WorkspaceId, out _))
            {
                return BadRequest("Invalid request.");
            }
            var result = await _workspaceService.DeleteWorkspaceAsync(request);
            return Ok(result);
        }

        private bool ValidateCreateWorkspaceRequest(CreateWorkspaceRequest request)
        {
            if (request is null ||
                string.IsNullOrWhiteSpace(request.WorkspaceName) ||
                string.IsNullOrWhiteSpace(request.WorkspaceDescription) ||
                request.WorkspaceType == 0 ||
                !Guid.TryParse(request.WorkspaceOwner, out _))
            {
                return true;
            }
            return false;
        }
    }
}
