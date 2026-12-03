using MDMS.Application.DTOs;

namespace MDMS.Application.Interfaces;

public interface IReadRepository
{
    // Load the requested feature's preview data using the supplied filters.
    Task<PageDto?> ReadAsync(
        string feature,
        ReadFilter filter);
}