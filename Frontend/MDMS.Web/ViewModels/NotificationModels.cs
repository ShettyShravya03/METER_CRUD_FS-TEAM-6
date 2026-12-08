namespace MDMS.Web.ViewModels;

// Mirrors GET /api/notifications/summary from the Backend.
public record NotificationItem(
    int Id,
    string Type,
    string Message,
    bool IsRead,
    DateTime Timestamp);

public record NotificationSummary(
    int UnreadCount,
    List<NotificationItem> Latest);
