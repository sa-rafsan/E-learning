using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Web.Controllers;

[Authorize]
public sealed class SchedulesController : Controller
{
    [HttpGet("/Schedules")]
    [HttpGet("/Admin/Schedules")]
    public IActionResult Index()
    {
        return View();
    }
}
