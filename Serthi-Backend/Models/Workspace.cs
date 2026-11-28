namespace Serthi_Backend.Models
{
    public class Workspace
    {
    }

    public class CreateWorkspaceRequest
    {
        public string WorkspaceName { get; set; }
        public string WorkspaceDescription { get; set; }
        public int WorkspaceType { get; set; }
        public string WorkspaceOwner { get; set; }
        public string? WorkspacePassword { get; set; }
    }

    public class CreateWorkspaceResponse
    {
        public string WorkspaceName { get; set; }
        public string WorkspaceDescription { get; set; }
        public int WorkspaceType { get; set; }
        public string WorkspaceOwner { get; set; }
    }

    public class GetWorkspaceRequest
    {
        public string WorkspaceOwner { get; set; }
    }

    public class GetWorkspaceResponse
    {
        public string WorkspaceName { get; set; }
        public string WorkspaceDescription { get; set; }
        public int WorkspaceType { get; set; }
        public DateTime CreatedOn { get; set; }
    }

    public class UpdateWorkspaceRequest
    {
        public string WorkspaceId { get; set; }
        public string WorkspaceName { get; set; }
        public string WorkspaceDescription { get; set; }
        public int WorkspaceType { get; set; }
    }

    public class UpdateWorkspaceResponse
    {
        public string WorkspaceId { get; set; }
        public string WorkspaceName { get; set; }
        public string WorkspaceDescription { get; set; }
        public int WorkspaceType { get; set; }
    }

    public class DeleteWorkspaceRequest
    {
        public string WorkspaceId { get; set; }
    }

    public class DeleteWorkspaceResponse
    {
        public string WorkspaceId { get; set; }
        public bool IsDeleted { get; set; }
    }
}
