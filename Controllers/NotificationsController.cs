using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OBManagementAPI.Models;

namespace OBManagementAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class NotificationsController : ControllerBase
    {
        private readonly ObmanagementContext _context;

        public NotificationsController(ObmanagementContext context)
        {
            _context = context;
        }

        // GET api/notifications/{accountId}?unreadOnly=true
        [HttpGet("{accountId}")]
        public async Task<IActionResult> GetNotifications(int accountId, bool unreadOnly = false)
        {
            var query = _context.Notifications
                .Where(n => n.RecipientAccountId == accountId);

            if (unreadOnly)
                query = query.Where(n => !n.IsRead);

            var raw = await query
                .OrderByDescending(n => n.Id)
                .Select(n => new
                {
                    id = n.Id,
                    type = n.Type,
                    title = n.Title,
                    message = n.Message,
                    taskId = n.TaskId,
                    taskDescription = n.Task != null ? n.Task.Description : null,
                    taskStatus = n.Task != null ? n.Task.Status : null,
                    taskTripId = n.Task != null ? n.Task.TripId : null,
                    taskIsOutsideCampus = n.Task != null && n.Task.IsOutsideCampus,
                    taskIsGeofence = n.Task != null && n.Task.GeofenceTaskDetail != null,
                    officeBoyId = n.OfficeBoyAccountId,
                    officeBoyName = n.OfficeBoyAccount != null ? n.OfficeBoyAccount.Name : null,
                    officeBoyImageUrl = n.OfficeBoyAccount != null ? n.OfficeBoyAccount.ProfileImageUrl : null,
                    floorId = n.FloorId,
                    floorNumber = n.Floor != null ? n.Floor.Number : null,
                    locationId = n.LocationId,
                    locationName = n.Location != null ? n.Location.Name : null,
                    latitude = n.Location != null ? n.Location.Latitude : null,
                    longitude = n.Location != null ? n.Location.Longitude : null,
                    isRead = n.IsRead,
                    createdAt = n.CreatedAt
                })
                .ToListAsync();

            var tripIds = raw
                .Where(n => n.taskTripId.HasValue)
                .Select(n => n.taskTripId!.Value)
                .Distinct()
                .ToList();

            var openTripIds = await _context.Tasks
                .Where(t => t.TripId != null &&
                            tripIds.Contains(t.TripId.Value) &&
                            (t.Status == "Pending" || t.Status == "In Progress"))
                .Select(t => t.TripId!.Value)
                .Distinct()
                .ToListAsync();

            var tripCounts = await _context.Tasks
                .Where(t => t.TripId != null &&
                            tripIds.Contains(t.TripId.Value) &&
                            t.Status != "Completed")
                .GroupBy(t => t.TripId!.Value)
                .Select(g => new { TripId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.TripId, g => g.Count);

            var facultyFloorIds = await _context.FacultyMemberOffices
                .Where(f => f.FacultyAccountId == accountId && f.Office != null)
                .Select(f => f.Office.BuildingFloorId)
                .Distinct()
                .ToListAsync();

            var officeBoyIds = raw
                .Where(n => n.officeBoyId.HasValue)
                .Select(n => n.officeBoyId!.Value)
                .Distinct()
                .ToList();

            var officeBoyFloors = await _context.OfficeBoyAssignedFloors
                .Where(a => officeBoyIds.Contains(a.OfficeBoyAccountId) && a.Status == "Active")
                .Select(a => new { a.OfficeBoyAccountId, a.FloorId })
                .ToListAsync();

            var notifications = raw.Select(n =>
            {
                bool sameFloor = n.officeBoyId.HasValue && officeBoyFloors
                    .Any(a => a.OfficeBoyAccountId == n.officeBoyId.Value &&
                              facultyFloorIds.Contains(a.FloorId));

                bool canAddTask =
                    n.type == "OutsideCampusTask" &&
                    n.taskIsOutsideCampus &&
                    !n.taskIsGeofence &&
                    n.taskStatus != "Completed" &&
                    n.taskTripId.HasValue &&
                    openTripIds.Contains(n.taskTripId.Value) &&
                    sameFloor;

                int tripTaskCount = n.taskTripId.HasValue &&
                                    tripCounts.TryGetValue(n.taskTripId.Value, out var count)
                    ? count
                    : 0;

                return new
                {
                    id = n.id,
                    type = n.type,
                    title = n.title,
                    message = n.message,
                    taskId = n.taskId,
                    taskDescription = n.taskDescription,
                    taskStatus = n.taskStatus,
                    tripId = n.taskTripId,
                    canAddTask,
                    tripTaskCount,
                    officeBoyId = n.officeBoyId,
                    officeBoyName = n.officeBoyName,
                    officeBoyImageUrl = n.officeBoyImageUrl,
                    floorId = n.floorId,
                    floorNumber = n.floorNumber,
                    locationId = n.locationId,
                    locationName = n.locationName,
                    latitude = n.latitude,
                    longitude = n.longitude,
                    isRead = n.isRead,
                    createdAt = n.createdAt
                };
            }).ToList();

            return Ok(notifications);
        }

        // GET api/notifications/{accountId}/unread-count
        [HttpGet("{accountId}/unread-count")]
        public async Task<IActionResult> GetUnreadCount(int accountId)
        {
            var count = await _context.Notifications
                .CountAsync(n => n.RecipientAccountId == accountId && !n.IsRead);

            return Ok(new { unreadCount = count });
        }

        // PUT api/notifications/{id}/read
        [HttpPut("{id}/read")]
        public async Task<IActionResult> MarkRead(int id, [FromBody] MarkNotificationReadRequest request)
        {
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == id && n.RecipientAccountId == request.AccountId);

            if (notification == null)
                return NotFound(new { message = "Notification not found" });

            notification.IsRead = true;
            await _context.SaveChangesAsync();

            return Ok(new { message = "Notification marked as read" });
        }

        // PUT api/notifications/read-all/{accountId}
        [HttpPut("read-all/{accountId}")]
        public async Task<IActionResult> MarkAllRead(int accountId)
        {
            var notifications = await _context.Notifications
                .Where(n => n.RecipientAccountId == accountId && !n.IsRead)
                .ToListAsync();

            foreach (var notification in notifications)
                notification.IsRead = true;

            await _context.SaveChangesAsync();

            return Ok(new { message = "All notifications marked as read", count = notifications.Count });
        }

        // DELETE api/notifications/clear/{accountId}
        // PURPOSE: Remove notifications for this account (used by "Clear all" in UI).
        [HttpDelete("clear/{accountId}")]
        public async Task<IActionResult> ClearAll(int accountId)
        {
            var notifications = await _context.Notifications
                .Where(n => n.RecipientAccountId == accountId)
                .ToListAsync();

            if (notifications.Count == 0)
                return Ok(new { message = "No notifications to clear", count = 0 });

            _context.Notifications.RemoveRange(notifications);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Notifications cleared", count = notifications.Count });
        }
    }

    public class MarkNotificationReadRequest
    {
        public int AccountId { get; set; }
    }
}
