namespace Serthi_Backend.Models
{
    public class Tasks
    {
        public string TaskId { get; set; } = string.Empty;
        public string TaskNumber { get; set; } = string.Empty;
        public string TaskName { get; set; } = string.Empty;
        public string TaskDescription { get; set; } = string.Empty;
        public DateTime DueOn { get; set; }
        public string CreatedBy { get; set; } = string.Empty;
        public string AssignedTo { get; set; } = string.Empty;
        public string Priority { get; set; } = string.Empty;
        public bool IsRecurring { get; set; } = false;
        public string Status { get; set; } = string.Empty;
        public bool IsCompleted { get; set; } = false;
        public DateTime CreatedOn { get; set; }
        public DateTime UpdatedOn { get; set; }
    }

    public class CreateTaskRequest
    {
        public string WorkspaceId { get; set; } = string.Empty;
        public string TaskName { get; set; }
        public string Description { get; set; } = string.Empty;
        public string CreatedByUserId { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
        public string AssignedToUserId { get; set; } = string.Empty;
        public string Priority { get; set; } = "Medium";
        public bool IsRecurring { get; set; } = false;
    }

    public class CreateTaskResponse
    {
        public string TaskId { get; set; } = string.Empty;
    }

    public class UpdateTaskRequest
    {
        public string TaskId { get; set; }
        public string WorkspaceId { get; set; }
        public string? TaskName { get; set; }
        public string? Description { get; set; }
        public DateTime DueDate { get; set; }
        public string? AssignedToUserId { get; set; }
        public string? Priority { get; set; }
        public bool? IsRecurring { get; set; }
        public string? Status { get; set; }
        public string? isCompleted { get; set; }
        public string? ChangedBy { get; set; }
        public string? Comment { get; set; }
    }

    public class UpdateTaskResponse
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class AddCommentRequest
    {
        public string TaskId { get; set; }
        public string Comment { get; set; } = string.Empty;
        public string UserId { get; set; }
    }

    public class AddCommentResponse
    {
        public bool IsSuccess { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
