using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TutorPlatform.Api.Auth;
using TutorPlatform.Api.Contracts;
using TutorPlatform.Api.Data;
using TutorPlatform.Core;
using TutorPlatform.Core.Entities;

namespace TutorPlatform.Api.Controllers;


[ApiController]
[Route("api/[controller]")]
public class LessonsController (AppDbContext db, CurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = $"{Roles.Teacher},{Roles.Student}")]
    public async Task<ActionResult<List<LessonResponse>>> Get(
        [FromQuery] DateTime from, [FromQuery] DateTime to)
    {
        if (from >= to)
        {
            return BadRequest("Invalid time period");
        }

        var userId = await currentUser.GetTeacherIdAsync();
        
        List<LessonResponse> lessons;
        
        if (userId is not null)
        { 
            lessons = await db.Lessons
                .AsNoTracking()
                .Where(l => l.TeacherId == userId && l.Start >= from && l.Start < to)
                .OrderBy(l => l.Start)
                .Select (l => LessonResponse.From(l))
                .ToListAsync();
        }
        else
        {
            userId = await currentUser.GetStudentIdAsync();
            lessons = await db.Lessons
                .AsNoTracking()
                .Where(l => l.StudentId == userId && l.Start >= from && l.Start < to)
                .OrderBy(l => l.Start)
                .Select (l => LessonResponse.From(l))
                .ToListAsync();
        }
    
        return Ok(lessons);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = $"{Roles.Teacher},{Roles.Student}")]
    public async Task<ActionResult<LessonResponse>> GetById(Guid id)
    {
        var lesson = await db.Lessons
            .AsNoTracking()
            .Where (l => l.Id == id)
            .Select (l => LessonResponse.From(l))
            .FirstOrDefaultAsync();

        var userId = await currentUser.GetTeacherIdAsync();
        if (userId is null)
        {
            userId = await currentUser.GetStudentIdAsync();
        }

        if (lesson is null)
        {
            return NotFound();
        }

        if (lesson.StudentId != userId && lesson.TeacherId != userId)
        {
            return Forbid();
        }

        return Ok(lesson);

    }
    
    [HttpPost]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<LessonResponse>> Create(CreateLessonRequest request)
    {
        var studentExists = await db.Students.AnyAsync(s => s.Id == request.StudentId);
        if (!studentExists)
        {
            return NotFound("Student not found");
        }

        var teacherId = await currentUser.GetTeacherIdAsync();
        
        if (teacherId is null)
        {
            return Forbid();
        }
        
        var belongs = await db.Students
            .AnyAsync(s => s.Id == request.StudentId && s.Teacher!.Id == teacherId);
        
        if (!belongs)
        {
            return BadRequest("It's not your student");
        }
        
        var lesson = new Lesson(teacherId.Value, request.StudentId, request.Start, TimeSpan.FromMinutes(request.DurationMinutes));

        var existing = await LoadLessonsAround(lesson.TeacherId, lesson.Start);
        
        LessonScheduler.EnsureNoConflicts(lesson, existing);
        
        db.Lessons.Add(lesson);
        await db.SaveChangesAsync();
        
        return CreatedAtAction(nameof(GetById), new { id = lesson.Id }, LessonResponse.From(lesson));
    }
    
    [HttpPost("{id:guid}/complete")]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<LessonResponse>> Complete(Guid id)
    {
        var lesson = await db.Lessons.FindAsync(id);
        if (lesson is null)
        {
            return NotFound();
        }
        
        var userId = await currentUser.GetTeacherIdAsync();

        if (lesson.TeacherId != userId)
        {
            return Forbid();
        }

        lesson.Complete();
        await db.SaveChangesAsync();

        return Ok(LessonResponse.From(lesson));
    }
    
    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<LessonResponse>> Cancel(Guid id)
    {
        var lesson = await db.Lessons.FindAsync(id);
        if (lesson is null)
        {
            return NotFound();
        }
        
        var userId = await currentUser.GetTeacherIdAsync();

        if (lesson.TeacherId != userId)
        {
            return Forbid();
        }

        lesson.Cancel();
        await db.SaveChangesAsync();

        return Ok(LessonResponse.From(lesson));
    }

    [HttpPost("{id:guid}/reschedule")]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<LessonResponse>> Reschedule(Guid id, RescheduleLessonRequest request)
    {
        var lesson = await db.Lessons.FindAsync(id);
        if (lesson is null)
        {
            return NotFound();
        }
        
        var userId = await currentUser.GetTeacherIdAsync();

        if (lesson.TeacherId != userId)
        {
            return Forbid();
        }
        
        lesson.Reschedule(request.Start, TimeSpan.FromMinutes(request.DurationMinutes));
        
        var existing = await LoadLessonsAround(lesson.TeacherId, lesson.Start);
        
        LessonScheduler.EnsureNoConflicts(lesson, existing);
        
        await db.SaveChangesAsync();
        return Ok(LessonResponse.From(lesson));
    }

    private async Task<List<Lesson>> LoadLessonsAround(Guid teacherId, DateTime start)
    {
        var from = start.AddDays(-1);
        var to = start.AddDays(1);

        return await db.Lessons
            .AsNoTracking()
            .Where(l => l.TeacherId == teacherId && l.Start >= from && l.Start < to)
            .ToListAsync();
    }
}