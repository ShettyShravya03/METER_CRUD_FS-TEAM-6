namespace MDMS.Application.Interfaces;

public record AccountScope(
    int UserId,
    string Role,
    int? ZoneId);

public interface ICurrentAccount
{
    Task<AccountScope?> GetAsync(int userId);
}