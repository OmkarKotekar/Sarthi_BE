using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Npgsql;
using Sarthi.Models;
using Sarthi.Services;

namespace Sarthi.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AuthService _authService;

        public AuthController(AuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("Register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            RegisterResponse response = new RegisterResponse();
            if(ValidateRegisterRequest(request))
            {
                return BadRequest(response);
            }
            if (await _authService.UserExist(request))
            {
                return Conflict("A user with this email or mobile number already exists.");
            }

            try
            {
                response = await _authService.RegisterServiceAsync(request);
                return Ok(response);
            }
            catch (PostgresException exception) when (exception.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                return Conflict("A user with this email or mobile number already exists.");
            }
        }

        [HttpPost("Login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            LoginResponse response = new LoginResponse();
            if (string.IsNullOrEmpty(request.UserName) || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Mobile) || string.IsNullOrEmpty(request.Password))
            {
                return BadRequest(response);
            }
            try
            {
                response = await _authService.LoginServiceAsync(request);
                return Ok(response);
            }
            catch (Exception)
            {
                return Unauthorized("Invalid credentials.");
            }
        }

        [Authorize]
        [HttpGet("Profile")]
        public async Task<IActionResult> GetProfile()
        {
            try
            {
                var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);

                if (!Guid.TryParse(userIdValue, out var userId))
                {
                    return Unauthorized("User ID claim not found.");
                }

                var response = await _authService.GetProfileAsync(userId);
                return Ok(response);
            }
            catch (Exception)
            {
                return StatusCode(500, "An error occurred while retrieving the profile.");
            }
        }

        private bool ValidateRegisterRequest(RegisterRequest request)
        {
            if (string.IsNullOrEmpty(request.Name) || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Mobile) || string.IsNullOrEmpty(request.Password))
            {
                return true;
            }
            return false;
        }
    }
}
