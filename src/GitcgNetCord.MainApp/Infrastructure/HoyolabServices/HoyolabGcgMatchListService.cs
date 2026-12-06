using HoyolabHttpClient;
using HoyolabHttpClient.Responses.GcgMatchList;

namespace GitcgNetCord.MainApp.Infrastructure.HoyolabServices;

/// <summary>
/// Wraps HoYoLAB GCG matchList API calls for match tracking.
/// </summary>
public class HoyolabGcgMatchListService(HoyolabHttpClientService hoyolab)
{
    public async Task<Data> GetGcgMatchListAsync(
        string server,
        string uid,
        HoyolabAuthorize? authorize = null,
        CancellationToken cancellationToken = default
    )
    {
        return await hoyolab.GetGcgMatchListAsync(server, uid, authorize, cancellationToken);
    }
}
