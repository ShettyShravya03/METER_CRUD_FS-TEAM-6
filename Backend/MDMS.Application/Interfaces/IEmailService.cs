namespace MDMS.Application.Interfaces;

public interface IEmailService
{
    Task SendAsync(
        string recipient,
        string subject,
        string body);
}