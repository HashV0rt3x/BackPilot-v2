using Backup.Service.DTOs.Users;
using Backup.Service.Helpers;
using Backup.Service.IServices;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Backup.Controllers;

[Route("api/[controller]")]
[ApiController]
public class UsersController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly ILogger<UsersController> _logger;

    public UsersController(IUserService userService, ILogger<UsersController> logger)
    {
        _userService = userService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetAllAsync([FromQuery] string? search)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is requesting all users. Search: {Search}", userId, search);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(item => item == "User_Get");
        if (hasPermission is null)
            return BadRequest("Don't have permission.");

        string normalizedSearch = search?.ToLower() ?? "";

        var users = await _userService.GetAllAsync(
            item => (item.FullName ?? "").ToLower().Contains(normalizedSearch));

        return Ok(users);
    }

    [HttpGet("{userId}"), Authorize]
    public async Task<IActionResult> GetById(Guid userId)
    {
        var currentUserId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is requesting user by ID: {TargetUserId}", currentUserId, userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(item => item == "User_Get");

        if (hasPermission is not null)
        {
            var user = await _userService.GetAsync(user => user.Id == userId);
            if (user == null)
            {
                return NotFound($"User with ID {userId} not found.");
            }
            return Ok(user);
        }
        return BadRequest("Don't have permission.");
    }

    [HttpPost]
    public async Task<ActionResult<UserForViewDto>> CreateUser(UserForCreationDto userForCreationDto)
    {
        var userId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is creating a new user.", userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(item => item == "User_Create");

        if (hasPermission is not null)
        {
            var userDto = await _userService.CreateAsync(userForCreationDto);
            return CreatedAtAction(nameof(CreateUser), new { id = userDto }, userDto);
        }
        return BadRequest("Don't have permission.");
    }

    [HttpDelete, Authorize]
    public async Task<IActionResult> DeleteUser(Guid userId)
    {
        var currentUserId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is deleting user with ID: {TargetUserId}", currentUserId, userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(item => item == "User_Delete");

        if (hasPermission is not null)
        {
            var isDeleted = await _userService.DeleteAsync(user => user.Id == userId);
            if (!isDeleted)
            {
                return NotFound($"User with ID {userId} not found.");
            }
            return NoContent();
        }
        return BadRequest("Don't have permission.");
    }

    [HttpPut("{userId}"), Authorize]
    public async Task<IActionResult> UpdateUser(Guid userId, [FromBody] UserForUpdateDto userForUpdateDto)
    {
        var currentUserId = HttpContextHelper.UserId;
        _logger.LogInformation("User {UserId} is updating user with ID: {TargetUserId}", currentUserId, userId);

        var hasPermission = HttpContextHelper.UserPermission.FirstOrDefault(item => item == "User_Update");

        if (hasPermission is not null)
        {
            if (userForUpdateDto == null)
            {
                return BadRequest("User data is required.");
            }
            var updatedUser = await _userService.UpdateAsync(userId, userForUpdateDto);
            if (updatedUser == null)
            {
                return NotFound($"User with ID {userId} not found.");
            }
            return Ok(updatedUser);
        }
        return BadRequest("Don't have permission.");
    }
}

