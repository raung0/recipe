using Microsoft.AspNetCore.Mvc;

namespace Application.Controllers;

[ApiController]
[Route("Error")]
public sealed class ErrorController : ControllerBase {
    [HttpGet]
    public IActionResult Index() {
        var exception = HttpContext.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerPathFeature>();
        var statusCode = HttpContext.Response.StatusCode;

        return Problem(
            statusCode: statusCode,
            title: statusCode >= 500 ? "An unexpected error occurred." : "The request could not be completed.",
            instance: exception?.Path);
    }
}
