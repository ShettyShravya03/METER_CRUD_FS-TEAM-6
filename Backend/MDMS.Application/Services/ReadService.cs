using MDMS.Application.DTOs;
using MDMS.Application.Interfaces;

namespace MDMS.Application.Services;

public class ReadService(
    IReadRepository repository)
{
    // Forward the page query to the read repository.
    public Task<PageDto?> ReadAsync(
        string feature,
        ReadFilter filter)
    {
        return repository.ReadAsync(
            feature, filter);
    }
}