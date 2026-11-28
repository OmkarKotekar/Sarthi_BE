namespace Serthi_Backend.Models
{
    public class WorkspaceMembers
    {
        public string UserName { get; set; } = string.Empty;
        public Guid WorkspaceId { get; set; }
        public Guid UserId { get; set; }
        public string Role { get; set; } = string.Empty;
        public DateTime JoinedOn { get; set; }
        public long JoinSequence { get; set; }
    }   

    public class AddWorkspaceMemberRequest
    {
        public string WorkspaceId { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
    }

    public class AddWorkspaceMemberResponse
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
