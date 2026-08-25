using DatacenterRag.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace DatacenterRag.Api.Controllers;

[ApiController]
[Route("api/health")]
public class HealthController : ControllerBase
{
    [HttpGet]
    public ActionResult<HealthDto> Get() =>
        Ok(new HealthDto("ok", DateTime.UtcNow, "1.0.0"));
}
