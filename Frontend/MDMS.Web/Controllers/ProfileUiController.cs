using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MDMS.Web.Services.ApiClient;

namespace MDMS.Web.Controllers;

[Authorize]
[Route("ajax/profile")]
public class ProfileUiController(MdmsClient api) : Controller
{
    [HttpPut("password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordInput input)
    {
        if (string.IsNullOrWhiteSpace(input.CurrentPassword) ||
            string.IsNullOrWhiteSpace(input.NewPassword) ||
            input.NewPassword.Length < 8)
            return BadRequest(new { message = "Enter your current password and a new password of at least 8 characters." });

        var (success, message) = await api.SendAsync(
            HttpMethod.Put, "api/profile/password",
            new { currentPassword = input.CurrentPassword, newPassword = input.NewPassword });

        return StatusCode(success ? 200 : 400, new { message });
    }

    [HttpPut("notifications")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotifications([FromBody] NotificationInput input)
    {
        var (success, message) = await api.SendAsync(
            HttpMethod.Put, "api/profile/notifications",
            new { emailEnabled = input.EmailEnabled, smsEnabled = input.SmsEnabled });

        return StatusCode(success ? 200 : 400, new { message });
    }

    public sealed class ChangePasswordInput
    {
        public string CurrentPassword { get; set; } = "";
        public string NewPassword { get; set; } = "";
    }

    public sealed class NotificationInput
    {
        public bool EmailEnabled { get; set; }
        public bool SmsEnabled { get; set; }
    }
}
