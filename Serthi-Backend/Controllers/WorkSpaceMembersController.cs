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
    public class WorkspaceMembersController : ControllerBase
    {
        private readonly WorkspaceMembersService _workspaceMemberService;

        public WorkspaceMembersController(WorkspaceMembersService workspaceMemberService)
        {
            _workspaceMemberService = workspaceMemberService;
        }

        [Authorize]
        [HttpPost("AddMember")]
        public async Task<IActionResult> AddWorkspaceMember([FromBody] AddWorkspaceMemberRequest request)
        {
            AddWorkspaceMemberResponse response = new AddWorkspaceMemberResponse();
            if (ValidateAddWorkspaceMemberRequest(request))
            {
                return BadRequest(response);
            }

            try
            {
                response = await _workspaceMemberService.AddWorkspaceMemberAsync(request);
                return Ok(response);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return Conflict("User already exists in this workspace.");
            }
        }

        [Authorize]
        [HttpGet("GetMembers/{workspaceId}")]
        public async Task<IActionResult> GetWorkspaceMembers(string workspaceId)
        {
            List<WorkspaceMembers> response = new List<WorkspaceMembers>();
            if (!Guid.TryParse(workspaceId, out var parsedWorkspaceId))
            {
                return BadRequest("Invalid workspace ID.");
            }
            try
            {
                response = await _workspaceMemberService.GetWorkspaceMembersAsync(parsedWorkspaceId);
                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Internal server error: {ex.Message}");
            }
        }

        private bool ValidateAddWorkspaceMemberRequest(AddWorkspaceMemberRequest request)
        {
            if (request is null ||
                !Guid.TryParse(request.WorkspaceId, out _) ||
                !Guid.TryParse(request.UserId, out _))
            {
                return true;
            }

            return false;
        }
    }
}
