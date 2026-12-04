using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SocialFlow.Tests.TestEndpoints;

[ApiController]
[Authorize]
[Route("api/v1/test/session")]
public class TestSessionController : ControllerBase
{
    [HttpGet]
    public IActionResult GetSession()
    {
        return NoContent();
    }
}