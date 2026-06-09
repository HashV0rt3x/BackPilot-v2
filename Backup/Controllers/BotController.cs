using Backup.Service.DTOs.BotDtos;
using Backup.Service.Helpers;
using Backup.Service.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Backup.Controllers;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class BotController : Controller
{
    private readonly IBotService _botService;
    private readonly ILogger<BotController> _logger;

    public BotController(IBotService botService, ILogger<BotController> logger)
    {
        _botService = botService;
        _logger = logger;
    }

    [HttpPost]
    public async Task<ActionResult<BotForViewDto>> Create(BotForCreationDto forViewDto)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is creating a new bot.", userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Bot_Create");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var botDto = await _botService.CreateAsync(forViewDto);
        return CreatedAtAction(nameof(Create), new { id = botDto.Id }, botDto);
    }

    [HttpGet("{BotId}")]
    public async Task<IActionResult> GetById(Guid BotId)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} requested bot with ID: {BotId}", userId, BotId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Bot_Get");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var bot = await _botService.GetAsync(item => item.Id == BotId,includes:["DatabaseCreations"]);
        if (bot == null)
        {
            return NotFound($"Bot with ID {BotId} not found.");
        }
        return Ok(bot);
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync()
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} requested all bots.", userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Bot_Get");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var bots = await _botService.GetAllAsync(includes:["DatabaseCreations"]);
        return Ok(bots);
    }

    [HttpDelete("{BotId}")]
    public async Task<IActionResult> Delete(Guid BotId)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is deleting bot with ID: {BotId}", userId, BotId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Bot_Delete");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        var isDeleted = await _botService.DeleteAsync(item => item.Id == BotId);
        if (!isDeleted)
        {
            return NotFound($"Bot with ID {BotId} not found.");
        }
        return NoContent();
    }

    [HttpPatch("{BotId}")]
    public async Task<IActionResult> Update(Guid BotId, [FromBody] BotForCreationDto dto)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is updating bot with ID: {BotId}", userId, BotId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(p => p == "Bot_Update");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        if (dto == null)
        {
            return BadRequest("Bot data is required.");
        }

        var updated = await _botService.UpdateAsync(BotId, dto);
        if (updated == null)
        {
            return NotFound($"Bot with ID {BotId} not found.");
        }

        return Ok(updated);
    }
}
