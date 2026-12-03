namespace TutorPlatform.Api.Contracts;

public record CreateLessonRequest(Guid StudentId, DateTime Start, int DurationMinutes);