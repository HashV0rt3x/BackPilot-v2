using Backup.Domain.Entitys;
using Microsoft.AspNetCore.Mvc;
using System.IO;
using System.Threading.Tasks;

[ApiController]
[Route("api/[controller]")]
public class S3FilesController : ControllerBase
{
    private readonly S3Service _s3Service;

    public S3FilesController(S3Service s3Service)
    {
        _s3Service = s3Service;
    }

    // GET: api/s3files
    [HttpGet]
    public async Task<ActionResult<List<FileRecord>>> GetAllFiles()
    {
        var files = await _s3Service.GetAllFilesAsync();
        return Ok(files);
    }

    // GET: api/s3files/download/{id}
    [HttpGet("download/{id}")]
    public async Task<IActionResult> DownloadFile(Guid id)
    {
        try
        {
            var fileRecord = await _s3Service.GetFileByIdAsync(id);
            if (fileRecord == null)
                return NotFound("File not found");

            var tempPath = Path.Combine(Path.GetTempPath(), fileRecord.FileName);
            await _s3Service.DownloadFileAsync(id, tempPath);

            var fileBytes = await System.IO.File.ReadAllBytesAsync(tempPath);
            System.IO.File.Delete(tempPath); // Clean up

            return File(fileBytes, "application/octet-stream", fileRecord.FileName);
        }
        catch (Exception ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }


}