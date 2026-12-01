using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SocialFlow.Application.Authentication.DTOs;

namespace SocialFlow.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController(IAntiforgery antiforgery) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("csrf")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None
    )]
    public ActionResult<CsrfResponse> GetCsrfToken()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);

        return Ok(new CsrfResponse(tokens.RequestToken!));
    }
}