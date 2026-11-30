
using Microsoft.AspNetCore.Mvc;

namespace SocialFlow.Tests.TestEndpoints;

[ApiController]
[Route("api/v1/test")]
public class TestExceptionController : ControllerBase
{
    [HttpGet("exception")]
    public IActionResult ThrowException()
    {
        throw new InvalidOperationException(
            "TEST_SENSITIVE_INFORMATION");
    }
}
