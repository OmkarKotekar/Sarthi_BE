namespace Sarthi.Models
{
    public class Auth
    {
    }

    public class RegisterRequest
    {
        public string Name { get; set; }
        public string Email { get; set; }
        public string Mobile { get; set; }
        public string Password { get; set; }
        public string? ProfilePicture { get; set; }
    }

    public class RegisterResponse
    {
        public string Name { get; set; }
        public string ProfilePicture { get; set; }
        public string Token { get; set; }
        public string PlanType { get; set; }
        public string[] UserPermissions { get; set; }
    }

    public class LoginRequest
    {
        public string UserName { get; set; }
        public string Email { get; set; }
        public string Mobile { get; set; }
        public string Password { get; set; }
    }

    public class LoginResponse
    {
        public string Name { get; set; }
        public string ProfilePicture { get; set; }
        public string Token { get; set; }
        public string PlanType { get; set; }
        public string[] UserPermissions { get; set; }

    }

    public class ProfileResponse
    {
        public string Name { get; set; }
        public string ProfilePicture { get; set; }
        public string PlanType { get; set; }
        public string[] UserPermissions { get; set; }
        public string Email { get; set; }
        public string Mobile { get; set; }
        public Guid UserId { get; set; }
    }
}
