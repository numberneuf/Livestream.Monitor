// Notice: Accesses the Holodex v2 API (https://holodex.net, https://docs.holodex.net/),
// provided by Holodex under the Holodex Public License on an "AS IS" BASIS, WITHOUT WARRANTIES
// OR CONDITIONS OF ANY KIND, either express or implied.

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ExternalAPIs.Holodex.Dto;
using ExternalAPIs.Holodex.Query;

namespace ExternalAPIs.Holodex;

public interface IHolodexReadonlyClient
{
    void SetApiKey(string apiKey);

    Task<List<HolodexVideo>> GetUsersLive(IReadOnlyCollection<string> channelIds, CancellationToken cancellationToken = default);

    Task<List<HolodexVideo>> GetLiveStreams(HolodexLiveQuery query, CancellationToken cancellationToken = default);

    Task<List<HolodexVideo>> GetVideos(HolodexLiveQuery query, CancellationToken cancellationToken = default);

    Task<HolodexChannel> GetChannel(string channelId, CancellationToken cancellationToken = default);

    Task<List<HolodexVideo>> GetChannelVideos(HolodexChannelVideosQuery query, CancellationToken cancellationToken = default);

    Task<List<HolodexAutocompleteItem>> SearchAutocomplete(string query, CancellationToken cancellationToken = default);

    Task<List<HolodexOrg>> GetOrganizations(CancellationToken cancellationToken = default);

    Task<List<HolodexTopic>> GetTopics(CancellationToken cancellationToken = default);
}
