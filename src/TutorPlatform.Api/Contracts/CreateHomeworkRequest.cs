namespace TutorPlatform.Api.Contracts;

public record CreateHomeworkRequest(Guid StudentId, string Title, string? Description, DateTime DueDate, string? MaterialsUrl = null);