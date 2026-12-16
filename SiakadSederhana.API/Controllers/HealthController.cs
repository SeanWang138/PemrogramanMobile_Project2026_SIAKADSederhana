using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SiakadSederhana.API.Options;

namespace SiakadSederhana.API.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class HealthController(IOptions<CheckInOptions> checkInOptions) : ControllerBase
    {
        [HttpGet]
        public IActionResult Get()
        {
            return Ok(new
            {
                status = "ok",
                serverTime = DateTimeOffset.UtcNow,
                timeZone = checkInOptions.Value.TimeZoneId
            });
        }
    }
}
