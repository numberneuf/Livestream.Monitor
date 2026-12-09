// Notice: Accesses the Holodex v2 API (https://holodex.net, https://docs.holodex.net/),
// provided by Holodex under the Holodex Public License on an "AS IS" BASIS, WITHOUT WARRANTIES
// OR CONDITIONS OF ANY KIND, either express or implied.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ExternalAPIs.Holodex.Dto;
using ExternalAPIs.Holodex.Query;

namespace ExternalAPIs.Holodex;

public class HolodexReadonlyClient : IHolodexReadonlyClient
{
    public const int MaxItemsPerPage = 50;
    private const int MaxChannelsPerUsersLiveRequest = 50;
    private const int MaxConcurrentRequests = 4;

    private readonly SemaphoreSlim requestSlots = new(MaxConcurrentRequests);
    private string apiKey;

    public void SetApiKey(string apiKey)
    {
        this.apiKey = apiKey?.Trim();
    }

    public async Task<List<HolodexVideo>> GetUsersLive(IReadOnlyCollection<string> channelIds, CancellationToken cancellationToken = default)
    {
        if (channelIds == null) throw new ArgumentNullException(nameof(channelIds));

        var distinctIds = channelIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct(StringComparer.Ordinal)
            .ToList();

        if (distinctIds.Count == 0) return [];

        var tasks = new List<Task<List<HolodexVideo>>>();
        for (var i = 0; i < distinctIds.Count; i += MaxChannelsPerUsersLiveRequest)
        {
            var batch = distinctIds.Skip(i).Take(MaxChannelsPerUsersLiveRequest).Select(Uri.EscapeDataString);
            var url = $"{RequestConstants.UsersLiveEndpoint}?channels={string.Join(",", batch)}";
            tasks.Add(ExecuteAuthenticatedRequest<List<HolodexVideo>>(url, cancellationToken));
        }

        var results = await Task.WhenAll(tasks);
        return results.Where(x => x != null).SelectMany(x => x).ToList();
    }

    public async Task<List<HolodexVideo>> GetLiveStreams(HolodexLiveQuery query, CancellationToken cancellationToken = default)
    {
        if (query == null) throw new ArgumentNullException(nameof(query));

        var url = RequestConstants.LiveEndpoint + query.ToQueryString(paginated: false);
        return await ExecuteAuthenticatedRequest<List<HolodexVideo>>(url, cancellationToken) ?? [];
    }

    public async Task<List<HolodexVideo>> GetVideos(HolodexLiveQuery query, CancellationToken cancellationToken = default)
    {
        if (query == null) throw new ArgumentNullException(nameof(query));

        var url = RequestConstants.VideosEndpoint + query.ToQueryString(paginated: false);
        return await ExecuteAuthenticatedRequest<List<HolodexVideo>>(url, cancellationToken) ?? [];
    }

    public Task<HolodexChannel> GetChannel(string channelId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(channelId)) throw new ArgumentNullException(nameof(channelId));

        var url = $"{RequestConstants.ChannelsEndpoint}/{Uri.EscapeDataString(channelId)}";
        return ExecuteAuthenticatedRequest<HolodexChannel>(url, cancellationToken);
    }

    public async Task<List<HolodexVideo>> GetChannelVideos(HolodexChannelVideosQuery query, CancellationToken cancellationToken = default)
    {
        if (query == null) throw new ArgumentNullException(nameof(query));

        var url = query.BuildUrl(paginated: false);
        return await ExecuteAuthenticatedRequest<List<HolodexVideo>>(url, cancellationToken) ?? [];
    }

    public async Task<List<HolodexAutocompleteItem>> SearchAutocomplete(string query, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];

        var formatted = query.Trim().Replace("#", "");
        if (formatted.Length == 0) return [];

        var url = $"{RequestConstants.SearchAutocompleteEndpoint}?q={Uri.EscapeDataString(formatted)}";
        return await ExecuteAuthenticatedRequest<List<HolodexAutocompleteItem>>(url, cancellationToken) ?? [];
    }

    public async Task<List<HolodexOrg>> GetOrganizations(CancellationToken cancellationToken = default)
    {
        // Static public org list hosted on holodex.net; do not attach the user API key header.
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(5));
        return await HttpClientExtensions.ExecuteRequest<List<HolodexOrg>>(RequestConstants.OrgsStaticEndpoint, deadline.Token) ?? [];
    }

    public async Task<List<HolodexTopic>> GetTopics(CancellationToken cancellationToken = default)
    {
        return await ExecuteAuthenticatedRequest<List<HolodexTopic>>(RequestConstants.TopicsEndpoint, cancellationToken) ?? [];
    }

    private async Task<T> ExecuteAuthenticatedRequest<T>(string request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            throw new InvalidOperationException("Holodex API key is not set.");

        await requestSlots.WaitAsync(cancellationToken);
        try
        {
            using var httpClient = HttpClientExtensions.CreateCompressionHttpClient();
            httpClient.DefaultRequestHeaders.Add(RequestConstants.ApiKeyHeader, apiKey);
            return await httpClient.ExecuteRequest<T>(request, cancellationToken);
        }
        finally
        {
            requestSlots.Release();
        }
    }
}
