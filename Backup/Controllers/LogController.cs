using Backup.Service.IServices;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Backup.Domain.Configurations;
using Backup.Domain.Entitys;

namespace Backup.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class LogController : ControllerBase
    {
        private readonly ILogService _logService;

        public LogController(ILogService logService)
        {
            _logService = logService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllAsync(
            [FromQuery] PaginationParams @params,
            [FromQuery] string? search
        )
        {
            
            // Call the service to get the logs with the necessary filters
            var logs = await _logService.GetAllAsync(
                @params
            );

            // Return the paginated logs as a response
            return Ok(logs);
        }
    }
}