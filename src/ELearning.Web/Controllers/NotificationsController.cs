using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Web.Controllers;

[Authorize]
public sealed class NotificationsController : Controller
{
    [HttpGet("/Notifications")]
    [HttpGet("/Notifications/Index")]
    public IActionResult Index()
    {
        return View();
    }
}
