using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TutorPlatform.Api.Auth;
using TutorPlatform.Api.Contracts;
using TutorPlatform.Api.Data;
using TutorPlatform.Core.Entities;

namespace TutorPlatform.Api.Controllers;


[ApiController]
[Route("api/[controller]")]
public class HomeworksController (AppDbContext db, CurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = $"{Roles.Teacher},{Roles.Student}")]
    public async Task<ActionResult<List<HomeworkResponse>>> Get()
    {
        var now = DateTime.UtcNow;

        var userId = await currentUser.GetTeacherIdAsync();

        var query = db.Homeworks.AsNoTracking();

        if (userId is not null)
        {
            query = query.Where(h => h.TeacherId == userId);
        } else {
            userId = await currentUser.GetStudentIdAsync();
            query = query.Where(h => h.StudentId == userId);
        }

        var homeworks = await query
            .OrderBy(h => h.DueDate)
            .Select(h => HomeworkResponse.From(h, now))
            .ToListAsync();
        
        return Ok(homeworks);
    }

    [HttpGet("{id:guid}")]
    [Authorize(Roles = $"{Roles.Teacher},{Roles.Student}")]
    public async Task<ActionResult<HomeworkResponse>> GetById(Guid id)
    {
        var now = DateTime.UtcNow;
        
        var homework = await db.Homeworks
            .AsNoTracking()
            .Where(h => h.Id == id)
            .Select(h => HomeworkResponse.From(h, now))
            .FirstOrDefaultAsync();
        
        if (homework is null)
        {
            return NotFound("Homework with such id not found");
        }
        
        var userId =  await currentUser.GetTeacherIdAsync();
        if (userId is not null)
        {
            if (homework.TeacherId != userId)
            {
                return Forbid();
            }
        }
        else
        {
            userId = await currentUser.GetStudentIdAsync();
            if (homework.StudentId != userId)
            {
                return Forbid();
            }
        }
        
        return Ok(homework);
    }
    
    [HttpPost]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<HomeworkResponse>> Create(CreateHomeworkRequest request)
    {
        var now = DateTime.UtcNow;
        
        var teacherId = await currentUser.GetTeacherIdAsync();
        
        var studentExists = await db.Students.AnyAsync(s => s.Id == request.StudentId);
        if (!studentExists)
        {
            return NotFound("Student not found");
        }
        
        var belongs = await db.Students.AnyAsync(s => s.Id == request.StudentId && s.Teacher!.Id == teacherId);
        if (!belongs)
        {
            return BadRequest("It's not your student");
        }

        if (teacherId is null)
        {
            return Forbid();
        }

        var homework = new Homework(teacherId.Value, request.StudentId, request.Title, request.Description,
            DateTime.UtcNow, request.DueDate, request.MaterialsUrl);
        
        db.Homeworks.Add(homework);
        await db.SaveChangesAsync();
        return CreatedAtAction(nameof(GetById),  new { id = homework.Id }, HomeworkResponse.From(homework, now));
    }

    [HttpPost("{id:guid}/submit")]
    [Authorize(Roles = Roles.Student)]
    public async Task<ActionResult<HomeworkResponse>> Submit(Guid id, SubmitRequest request)
    {
        var now = DateTime.UtcNow;
        
        var studentId = await currentUser.GetStudentIdAsync();
        
        var homework = await db.Homeworks.FindAsync(id);
        if (homework is null)
        {
            return NotFound("Homework with such id not found");
        }

        if (homework.StudentId != studentId)
        {
            return Forbid();
        }
        
        homework.Submit(request.Answer);
        await db.SaveChangesAsync();
        
        return Ok(HomeworkResponse.From(homework, now));
    }

    [HttpPost("{id:guid}/complete")]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<HomeworkResponse>> Complete(Guid id)
    {
        var now = DateTime.UtcNow;
        
        var teacherId = await currentUser.GetTeacherIdAsync();
        
        var homework = await db.Homeworks.FindAsync(id);
        if (homework is null)
        {
            return NotFound("Homework with such id not found");
        }

        if (homework.TeacherId != teacherId)
        {
            return Forbid();
        }
        
        homework.Complete();
        await db.SaveChangesAsync();
        
        return Ok(HomeworkResponse.From(homework, now));
    }
    
    [HttpPost("{id:guid}/return")]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<HomeworkResponse>> Return(Guid id, ReturnRequest request)
    {
        var now = DateTime.UtcNow;
        
        var teacherId = await currentUser.GetTeacherIdAsync();
        
        var homework = await db.Homeworks.FindAsync(id);
        if (homework is null)
        {
            return NotFound("Homework with such id not found");
        }
        
        if (homework.TeacherId != teacherId)
        {
            return Forbid();
        }
        
        homework.Return(request.Comment);
        await db.SaveChangesAsync();
        
        return Ok(HomeworkResponse.From(homework, now));
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = Roles.Teacher)]
    public async Task<ActionResult<HomeworkResponse>> Cancel(Guid id)
    {
        var now = DateTime.UtcNow;
        
        var teacherId = await currentUser.GetTeacherIdAsync();
        
        var homework = await db.Homeworks.FindAsync(id);
        if (homework is null)
        {
            return NotFound("Homework with such id not found");
        }
        
        if (homework.TeacherId != teacherId)
        {
            return Forbid();
        }
        
        homework.Cancel();
        await db.SaveChangesAsync();
        
        return Ok(HomeworkResponse.From(homework, now));
    }
}