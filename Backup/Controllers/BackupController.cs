using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/backup")]
public class BackupController : ControllerBase
{
    private readonly BackupTriggerService _backupTriggerService;

    public BackupController(BackupTriggerService backupTriggerService)
    {
        _backupTriggerService = backupTriggerService;
    }

    [HttpPost("trigger/{id}")]
    public async Task<IActionResult> TriggerBackup(Guid id)
    {
        var success = await _backupTriggerService.TriggerBackupAsync(id);
        if (!success)
            return NotFound($"Database with ID '{id}' not found.");

        return Ok($"Backup triggered for database ID: {id}");
    }
}