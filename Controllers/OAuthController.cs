using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace Demo.Controllers
{
    public class OAuthController : Controller
    {
        [HttpGet]
        public IActionResult GoogleLogin(string? returnUrl = "/")
        {
            var props = new AuthenticationProperties { RedirectUri = Url.Action("ExternalCallback", new { returnUrl }) };
            return Challenge(props, "Google");
        }

        [HttpGet]
        public IActionResult LinkedInLogin(string? returnUrl = "/")
        {
            var props = new AuthenticationProperties { RedirectUri = Url.Action("ExternalCallback", new { returnUrl }) };
            return Challenge(props, "LinkedIn");
        }

        [HttpGet]
        public async Task<IActionResult> ExternalCallback(string? returnUrl = "/")
        {
            // Here you would read external user info and map/login your internal user
            // For now just redirect home.
            return Redirect(returnUrl ?? "/");
        }
    }
}