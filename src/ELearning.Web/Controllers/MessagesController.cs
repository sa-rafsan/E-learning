using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ELearning.Web.Controllers;

[Authorize]
public sealed class MessagesController : Controller
{
    [HttpGet("/Messages")]
    [HttpGet("/Messages/Index")]
    public IActionResult Index(int? conversationId = null)
    {
        ViewData["InitialConversationId"] = conversationId;
        return View();
    }
}
