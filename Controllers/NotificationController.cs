using Microsoft.AspNetCore.Mvc;
using heart.Services;
using heart.Models;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace heart.Controllers
{
    public class NotificationController : Controller
    {
        private readonly NotificationService _notificationService;

        public NotificationController(NotificationService notificationService)
        {
            _notificationService = notificationService;
        }

        public async Task<IActionResult> Index()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return RedirectToPage("/Login");

            int userId = int.Parse(userIdClaim.Value);
            bool isAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";
            var notifications = await _notificationService.GetNotificationsAsync(userId, isAdmin, 50); // Get more for the full page
            ViewBag.Suggestions = await _notificationService.GetSuggestedAccountsAsync(userId, 10);
            
            // Mark as read when page is viewed
            await _notificationService.MarkAsReadAsync(userId, isAdmin);
            
            return View(notifications);
        }

        [HttpGet]
        public async Task<IActionResult> GetNotifications()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return Json(new { success = false });

            int userId = int.Parse(userIdClaim.Value);
            bool isAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";
            var notifications = await _notificationService.GetNotificationsAsync(userId, isAdmin);
            
            // Get Suggestions
            ViewBag.Suggestions = await _notificationService.GetSuggestedAccountsAsync(userId);
            
            return PartialView("_NotificationList", notifications);
        }

        [HttpGet]
        public async Task<IActionResult> GetUnreadCount()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return Json(new { success = false, count = 0 });

            int userId = int.Parse(userIdClaim.Value);
            bool isAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";
            int count = await _notificationService.GetUnreadCountAsync(userId, isAdmin);
            return Json(new { success = true, count });
        }

        [HttpPost]
        public async Task<IActionResult> MarkAsRead()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return Json(new { success = false });

            int userId = int.Parse(userIdClaim.Value);
            bool isAdmin = User.IsInRole("Admin") || User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value == "Admin";
            await _notificationService.MarkAsReadAsync(userId, isAdmin);
            return Json(new { success = true });
        }

        [HttpGet]
        public async Task<IActionResult> GetSuggestions()
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null) return Json(new { success = false });

            int userId = int.Parse(userIdClaim.Value);
            var suggestions = await _notificationService.GetSuggestedAccountsAsync(userId);
            return Json(new { success = true, suggestions });
        }

        [HttpGet]
        public async Task<IActionResult> MarkSingleRead(int id, string redirect = "/")
        {
            await _notificationService.MarkSingleAsReadAsync(id);
            return Redirect(redirect);
        }

        [HttpPost]
        public async Task<IActionResult> MarkSingleReadApi([FromForm] int id)
        {
            await _notificationService.MarkSingleAsReadAsync(id);
            return Json(new { success = true });
        }

        [HttpGet]
        public async Task<IActionResult> GetUserStatus(int targetUserId, string targetName = "")
        {
            var userIdClaim = User.FindFirst("UserId");
            if (userIdClaim == null || (!User.IsInRole("Admin") && User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value != "Admin"))
                return Json(new { success = false, message = "Unauthorized" });

            var status = await _notificationService.GetUserStatusAsync(targetUserId, targetName);
            if (status == null)
            {
                return Json(new { success = false, message = "User not found" });
            }

            return Json(new { success = true, data = status });
        }
    }
}
