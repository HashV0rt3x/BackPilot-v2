using Backup.Service.DTOs.DatabaseDtos;
using Backup.Service.Helpers;
using Backup.Service.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Backup.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class DatabaseController : Controller
{
    private readonly IDatabaseService _dbService;
    private readonly ILogger<DatabaseController> _logger;

    public DatabaseController(IDatabaseService dbService, ILogger<DatabaseController> logger)
    {
        _dbService = dbService;
        _logger = logger;
    }
    
    

    [HttpPost]
    public async Task<ActionResult<DatabaseForCreationDto>> Create(DatabaseForCreationDto dto)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is creating a database", userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Database_Create");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var dbDto = await _dbService.CreateAsync(dto);
        return CreatedAtAction(nameof(Create), new { id = dbDto.Id }, dbDto);
    }

    [HttpGet("{DbId}")]
    public async Task<IActionResult> GetById(Guid DbId)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} requested database with ID: {DbId}", userId, DbId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Database_Get");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var db = await _dbService.GetAsync(item => item.Id == DbId);
        if (db == null)
        {
            return NotFound($"Database with ID {DbId} not found.");
        }
        return Ok(db);
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} requested all databases", userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Database_Get");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var dbs = await _dbService.GetAllAsync();
        return Ok(dbs);
    }

    [HttpDelete("{DbId}")]
    public async Task<IActionResult> Delete(Guid DbId)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is deleting database with ID: {DbId}", userId, DbId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Database_Delete");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var isDeleted = await _dbService.DeleteAsync(item => item.Id == DbId);
        if (!isDeleted)
        {
            return NotFound($"Database with ID {DbId} not found.");
        }
        return NoContent();
    }

    [HttpPatch("{DbId}")]
    public async Task<IActionResult> Update(Guid DbId, [FromBody] DatabaseForCreationDto dto)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is updating database with ID: {DbId}", userId, DbId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Database_Update");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        if (dto == null)
        {
            return BadRequest("Database data is required.");
        }

        var updated = await _dbService.UpdateAsync(DbId, dto);
        if (updated == null)
        {
            return NotFound($"Database with ID {DbId} not found.");
        }

        return Ok(updated);
    }
}
