using Microsoft.AspNetCore.Mvc;

namespace SocialFlow.Tests.TestEndpoints;

[ApiController]
[Route("api/v1/test/csrf")]
public class TestCsrfController : ControllerBase
{
    [HttpPost]
    public IActionResult Execute()
    {
        return NoContent();
    }
}