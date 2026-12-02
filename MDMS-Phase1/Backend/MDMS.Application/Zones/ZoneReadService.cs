using MDMS.Application.Abstractions;
using MDMS.Application.ReadModels;

namespace MDMS.Application.Zones;

public sealed class ZoneReadService(IMdmsReadRepository repository)
{
    public Task<IReadOnlyList<ZoneSummary>> ListAsync(CancellationToken cancellationToken) => repository.GetZonesAsync(cancellationToken);
}
