// Notice: Accesses the Holodex v2 API (https://holodex.net, https://docs.holodex.net/),
// provided by Holodex under the Holodex Public License on an "AS IS" BASIS, WITHOUT WARRANTIES
// OR CONDITIONS OF ANY KIND, either express or implied.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using ExternalAPIs;
using ExternalAPIs.Holodex;
using ExternalAPIs.Holodex.Dto;
using ExternalAPIs.Holodex.Query;
using ExternalAPIs.Youtube;
using Livestream.Monitor.Core;
using Livestream.Monitor.Core.Settings;
using Livestream.Monitor.Model.Monitoring;

namespace Livestream.Monitor.Model.ApiClients;

public class HolodexApiClient(
    IHolodexReadonlyClient holodexClient,
    ISettingsHandler settingsHandler,
    IYoutubeReadonlyClient youtubeClient = null) : IApiClient
{
    public const string API_NAME = "holodex";

    private const string YoutubeBaseUrl = "https://www.youtube.com/";
    private const string HolodexBaseUrl = "https://holodex.net/";
    private const string AccountSettingsUrl = "https://holodex.net/login";

    private static class VodType
    {
        public const string Videos = "videos";
        public const string Clips = "clips";
        public const string Collabs = "collabs";
        public const string Upcoming = "upcoming";
    }

    private static readonly IReadOnlyList<StreamLanguage> SupportedStreamLanguages = StreamLanguage.FromCodes("en ja es zh id ko ru fr de pt vi tl");

    private static readonly string[] DefaultOrganizations =
    [
        "All Vtubers",
        "Hololive",
        "Nijisanji",
        "Independents",
        "VSpo",
        "Phase Connect",
        "Brave Group",
        "774inc",
        "Neo-Porte",
        "KAMITSUBAKI",
        "VShojo",
        "StelLive",
        "Varium",
        "Aogiri High School",
        "MillionProduction",
        "RK Music",
        "FIRST STAGE PRODUCTION",
        "V4Mirai",
        "globie",
        "VAllure",
    ];

    private static readonly ConcurrentDictionary<string, string> OrgShortNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Hololive"] = "Holo",
        ["Nijisanji"] = "Niji",
        ["Independents"] = "Indie",
        ["Phase Connect"] = "Phase",
        ["KAMITSUBAKI"] = "KT",
        ["Neo-Porte"] = "Neo",
        ["StelLive"] = "Stel",
        ["MillionProduction"] = "MilPro",
        ["FIRST STAGE PRODUCTION"] = "FSP",
        ["Production Kawaii"] = "Kawaii",
        ["Nori Pro"] = "Nori",
        ["Riot Music"] = "Riot",
        ["774inc"] = "774",
        ["Hoshimeguri Gakuen"] = "Stellar",
    };

    private static readonly Regex ChannelIdRegex = new(@"\AUC[A-Za-z0-9_-]{20,}\z", RegexOptions.Compiled);
    private static readonly Regex ChannelUrlRegex = new(@"(?:holodex\.net|youtube\.com)/channel/(?<id>UC[A-Za-z0-9_-]{20,})", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex YoutubeHandleUrlRegex = new(@"youtube\.com/@(?<handle>[A-Za-z0-9_.-]+)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly IHolodexReadonlyClient holodexClient = holodexClient ?? throw new ArgumentNullException(nameof(holodexClient));
    private readonly ISettingsHandler settingsHandler = settingsHandler ?? throw new ArgumentNullException(nameof(settingsHandler));
    private readonly HashSet<ChannelIdentifier> monitoredChannels = [];
    private readonly ConcurrentDictionary<string, HolodexChannel> channelCache = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> orgLookup = new(
        DefaultOrganizations.ToDictionary(org => org, org => org, StringComparer.OrdinalIgnoreCase),
        StringComparer.OrdinalIgnoreCase);

    private volatile string[] knownOrganizations = DefaultOrganizations;
    private volatile string[] knownTopics = [];
    private DateTimeOffset nextMetadataRefresh = DateTimeOffset.MinValue;

    public string ApiName => API_NAME;

    public bool HasChatSupport => true;

    public bool HasVodViewerSupport => true;

    public bool HasTopStreamsSupport => true;

    public bool HasTopStreamGameFilterSupport => true;

    public bool HasFollowedChannelsQuerySupport => false;

    public bool IsAuthorized => settingsHandler.Settings.Holodex.IsApiKeySet;

    public bool CanAuthorizeWithoutUserInput => false;

    public bool HasQuickQuerySupport => false;

    public List<string> VodTypes { get; } =
    [
        VodType.Videos,
        VodType.Clips,
        VodType.Collabs,
        VodType.Upcoming,
    ];

    public async Task Authorize(IUserDialogs screen)
    {
        if (IsAuthorized)
        {
            SyncApiKey();
            return;
        }

        if (screen == null) return;

        var openAccountPage = await screen.Confirm(
            title: "Holodex API Key Required",
            message: "Holodex requires a personal API key (X-APIKEY) from your Holodex Account Settings to query VTuber streams.\n\nWould you like to open Holodex Account Settings in your browser now?",
            affirmative: "Open Browser",
            negative: "Enter Key Directly");

        if (openAccountPage)
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(AccountSettingsUrl) { UseShellExecute = true });
            }
            catch (Exception)
            {
                // Ignore browser launch failures and still let the user paste their API key.
            }
        }

        var input = await screen.Prompt(
            title: "Holodex API Key",
            message: "Paste your Holodex API key from https://holodex.net/login (Account Settings -> API Key):");

        if (string.IsNullOrWhiteSpace(input))
        {
            await screen.ShowMessage("Authorization cancelled", "Holodex API key setup was cancelled. You can also set your API key anytime in Settings -> Holodex.");
            return;
        }

        settingsHandler.Settings.Holodex.ApiKey = input.Trim();
        settingsHandler.SaveSettings();
        SyncApiKey();
    }

    public Task<InitializeApiClientResult> Initialize(CancellationToken cancellationToken = default)
    {
        SyncApiKey();
        return Task.FromResult(new InitializeApiClientResult());
    }

    public async Task<string> FindChannelIconUrl(ChannelIdentifier channel, CancellationToken cancellationToken)
    {
        if (channel == null) return null;

        if (channelCache.TryGetValue(channel.ChannelId, out var cached) && !string.IsNullOrWhiteSpace(cached.Photo))
            return cached.Photo;

        if (!IsAuthorized) return null;

        SyncApiKey();
        var fetched = await holodexClient.GetChannel(channel.ChannelId, cancellationToken);
        if (fetched != null) channelCache[fetched.Id ?? channel.ChannelId] = fetched;
        return fetched?.Photo;
    }

    public Task<string> GetStreamUrl(LivestreamModel livestreamModel)
    {
        if (livestreamModel == null) throw new ArgumentNullException(nameof(livestreamModel));

        var openInHolodex = settingsHandler.Settings.Holodex.OpenInHolodex;
        var channelId = livestreamModel.ChannelIdentifier.ChannelId;
        var hasVideoId = !string.IsNullOrWhiteSpace(livestreamModel.Id) && livestreamModel.Id != channelId && !livestreamModel.Id.StartsWith("UC", StringComparison.Ordinal);

        if (livestreamModel.CanOpenStream && hasVideoId)
        {
            var url = openInHolodex
                ? $"{HolodexBaseUrl}watch/{livestreamModel.Id}"
                : $"{YoutubeBaseUrl}watch?v={livestreamModel.Id}";
            return Task.FromResult(url);
        }

        var channelUrl = openInHolodex
            ? $"{HolodexBaseUrl}channel/{channelId}"
            : $"{YoutubeBaseUrl}channel/{channelId}";
        return Task.FromResult(channelUrl);
    }

    public Task<string> GetChatUrl(LivestreamModel livestreamModel)
    {
        if (livestreamModel == null) throw new ArgumentNullException(nameof(livestreamModel));

        var channelId = livestreamModel.ChannelIdentifier.ChannelId;
        var hasVideoId = !string.IsNullOrWhiteSpace(livestreamModel.Id) && livestreamModel.Id != channelId && !livestreamModel.Id.StartsWith("UC", StringComparison.Ordinal);
        if (!hasVideoId)
            return Task.FromResult($"{HolodexBaseUrl}channel/{channelId}");

        return Task.FromResult($"{YoutubeBaseUrl}live_chat?v={livestreamModel.Id}&dark_theme=1&is_popout=1&from_gaming=1");
    }

    public async Task<List<LivestreamQueryResult>> AddChannel(ChannelIdentifier newChannel)
    {
        if (newChannel == null) throw new ArgumentNullException(nameof(newChannel));

        SyncApiKey();
        var resolvedId = await ResolveChannelId(newChannel.ChannelId);
        var channel = await holodexClient.GetChannel(resolvedId);
        if (channel == null || string.IsNullOrWhiteSpace(channel.Id))
            throw new HttpRequestWithStatusException(HttpStatusCode.NotFound, $"Channel '{newChannel.ChannelId}' was not found on Holodex.");

        channelCache[channel.Id] = channel;
        newChannel.OverrideChannelId(channel.Id);
        newChannel.DisplayName = FormatChannelName(channel, newChannel.DisplayName);
        monitoredChannels.Add(newChannel);

        return await QueryChannels([newChannel], CancellationToken.None);
    }

    public void AddChannelWithoutQuerying(ChannelIdentifier newChannel)
    {
        if (newChannel == null) throw new ArgumentNullException(nameof(newChannel));
        monitoredChannels.Add(newChannel);
    }

    public Task RemoveChannel(ChannelIdentifier channelIdentifier)
    {
        monitoredChannels.Remove(channelIdentifier);
        return Task.CompletedTask;
    }

    public Task<List<LivestreamQueryResult>> QueryChannels(CancellationToken cancellationToken) =>
        QueryChannels(monitoredChannels, cancellationToken);

    public Task<List<LivestreamQueryResult>> QueryChannelsQuickly(CancellationToken cancellationToken) =>
        throw new NotSupportedException();

    public Task<IReadOnlyList<StreamLanguage>> GetStreamLanguages() =>
        Task.FromResult(SupportedStreamLanguages);

    public async Task<TopStreamsResponse> GetTopStreams(TopStreamQuery topStreamQuery)
    {
        if (topStreamQuery == null) throw new ArgumentNullException(nameof(topStreamQuery));

        SyncApiKey();
        await EnsureMetadataLoaded();

        var holodexSettings = settingsHandler.Settings.Holodex;
        var (orgs, topics) = PartitionCategories(topStreamQuery.GameNames);
        var showUpcoming = holodexSettings.ShowUpcomingStreams;
        var maxUpcomingHours = showUpcoming ? Math.Max(1, holodexSettings.MaxUpcomingHours) : (int?)0;
        var languages = topStreamQuery.Languages.ToList();

        // When no specific org/topic filters are supplied, or a single org + up to one topic is supplied,
        // Holodex's server-side pagination can be used directly.
        if (orgs.Count <= 1 && topics.Count <= 1)
        {
            var requestLimit = Math.Clamp(topStreamQuery.Take + 1, 1, HolodexReadonlyClient.MaxItemsPerPage);
            var canFetchExtraOne = topStreamQuery.Take < HolodexReadonlyClient.MaxItemsPerPage;
            var query = new HolodexLiveQuery
            {
                Org = orgs.FirstOrDefault(),
                Topic = topics.FirstOrDefault(),
                Languages = languages,
                Status = showUpcoming ? null : "live",
                Type = "stream",
                Sort = "live_viewers",
                Order = "desc",
                Limit = canFetchExtraOne ? requestLimit : HolodexReadonlyClient.MaxItemsPerPage,
                Offset = topStreamQuery.Skip,
                MaxUpcomingHours = maxUpcomingHours,
            };

            var videos = await holodexClient.GetLiveStreams(query);
            var filtered = FilterActiveVideos(videos, showUpcoming, holodexSettings.MaxUpcomingHours);
            var hasNext = canFetchExtraOne ? filtered.Count > topStreamQuery.Take : videos.Count == HolodexReadonlyClient.MaxItemsPerPage;
            var pageItems = filtered.Take(topStreamQuery.Take).Select(MapTopStreamModel).ToList();

            return new TopStreamsResponse
            {
                LivestreamModels = pageItems,
                HasNextPage = hasNext,
            };
        }

        // Multiple organizations or topics: fan out and merge by live status then viewer count.
        var effectiveOrgs = orgs.Count > 0 ? orgs : [null];
        var effectiveTopics = topics.Count > 0 ? topics : [null];
        var fanOutLimit = Math.Clamp(topStreamQuery.Skip + topStreamQuery.Take + 1, 1, HolodexReadonlyClient.MaxItemsPerPage);
        var tasks = new List<Task<List<HolodexVideo>>>();

        foreach (var org in effectiveOrgs)
        {
            foreach (var topic in effectiveTopics)
            {
                tasks.Add(holodexClient.GetLiveStreams(new HolodexLiveQuery
                {
                    Org = org,
                    Topic = topic,
                    Languages = languages,
                    Status = showUpcoming ? null : "live",
                    Type = "stream",
                    Sort = "live_viewers",
                    Order = "desc",
                    Limit = fanOutLimit,
                    MaxUpcomingHours = maxUpcomingHours,
                }));
            }
        }

        var batches = await Task.WhenAll(tasks);
        var merged = FilterActiveVideos(batches.SelectMany(x => x), showUpcoming, holodexSettings.MaxUpcomingHours)
            .DistinctBy(v => v.Id, StringComparer.Ordinal)
            .OrderByDescending(IsLiveVideo)
            .ThenByDescending(v => v.LiveViewers ?? 0)
            .ThenBy(v => v.StartScheduled ?? DateTimeOffset.MaxValue)
            .ToList();

        var paged = merged.Skip(topStreamQuery.Skip).Take(topStreamQuery.Take).Select(MapTopStreamModel).ToList();
        return new TopStreamsResponse
        {
            LivestreamModels = paged,
            HasNextPage = merged.Count > topStreamQuery.Skip + topStreamQuery.Take,
        };
    }

    public async Task<List<string>> GetKnownGameNames(string filterGameName)
    {
        if (!IsAuthorized) return DefaultOrganizations.Where(x => MatchesFilter(x, filterGameName)).ToList();

        SyncApiKey();
        await EnsureMetadataLoaded();

        var filter = filterGameName?.Trim() ?? "";
        var suggestions = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddCandidate(string candidate)
        {
            if (!string.IsNullOrWhiteSpace(candidate) && seen.Add(candidate))
                suggestions.Add(candidate);
        }

        foreach (var org in knownOrganizations)
        {
            if (MatchesFilter(org, filter)) AddCandidate(org);
        }

        if (filter.Length >= 2)
        {
            try
            {
                var autocomplete = await holodexClient.SearchAutocomplete(filter);
                foreach (var item in autocomplete)
                {
                    if (string.Equals(item.Type, "org", StringComparison.OrdinalIgnoreCase))
                    {
                        var orgName = !string.IsNullOrWhiteSpace(item.Value) ? item.Value : item.Text;
                        orgLookup.TryAdd(orgName, orgName);
                        AddCandidate(orgName);
                    }
                    else if (string.Equals(item.Type, "topic", StringComparison.OrdinalIgnoreCase))
                    {
                        AddCandidate(item.Value);
                    }
                }
            }
            catch (Exception)
            {
                // Fall back to cached organizations and topics if autocomplete fails.
            }
        }

        foreach (var topic in knownTopics)
        {
            if (MatchesFilter(topic, filter)) AddCandidate(topic);
            if (suggestions.Count >= 60) break;
        }

        return suggestions;

        static bool MatchesFilter(string value, string filterText) =>
            string.IsNullOrEmpty(filterText) || value.Contains(filterText, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<IReadOnlyCollection<VodDetails>> GetVods(VodQuery vodQuery)
    {
        if (vodQuery == null) throw new ArgumentNullException(nameof(vodQuery));

        SyncApiKey();
        var channelId = await ResolveVodChannelId(vodQuery.StreamDisplayName);
        var selectedType = vodQuery.VodTypes?.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(selectedType)) selectedType = VodType.Videos;

        List<HolodexVideo> videos;
        if (selectedType.IsEqualTo(VodType.Upcoming))
        {
            var upcomingQuery = new HolodexLiveQuery
            {
                ChannelId = channelId,
                Status = "upcoming",
                Type = "stream",
                Includes = ["description", "live_info"],
                Sort = "start_scheduled",
                Order = "asc",
                Limit = Math.Clamp(vodQuery.Take, 1, HolodexReadonlyClient.MaxItemsPerPage),
                Offset = vodQuery.Skip,
                MaxUpcomingHours = 24 * 21,
            };
            videos = await holodexClient.GetLiveStreams(upcomingQuery);
        }
        else
        {
            var relationType = selectedType.IsEqualTo(VodType.Clips) ? VodType.Clips
                : selectedType.IsEqualTo(VodType.Collabs) ? VodType.Collabs
                : VodType.Videos;

            var channelVideosQuery = new HolodexChannelVideosQuery
            {
                ChannelId = channelId,
                RelationType = relationType,
                Includes = ["description", "live_info"],
                Limit = Math.Clamp(vodQuery.Take, 1, HolodexReadonlyClient.MaxItemsPerPage),
                Offset = vodQuery.Skip,
            };
            videos = await holodexClient.GetChannelVideos(channelVideosQuery);
        }

        var openInHolodex = settingsHandler.Settings.Holodex.OpenInHolodex;
        return videos.Select(video => MapVodDetails(video, openInHolodex)).ToList();
    }

    public Task<List<LivestreamQueryResult>> GetFollowedChannels(string userName) =>
        throw new NotSupportedException("Holodex does not expose public user follow lists by username.");

    private async Task<List<LivestreamQueryResult>> QueryChannels(
        IReadOnlyCollection<ChannelIdentifier> identifiers,
        CancellationToken cancellationToken)
    {
        if (identifiers.Count == 0) return [];

        SyncApiKey();
        var channelIds = identifiers.Select(x => x.ChannelId).ToList();
        var liveAndUpcoming = await holodexClient.GetUsersLive(channelIds, cancellationToken);

        var holodexSettings = settingsHandler.Settings.Holodex;
        var activeVideos = FilterActiveVideos(
            liveAndUpcoming,
            holodexSettings.ShowUpcomingStreams,
            holodexSettings.MaxUpcomingHours);

        var videosByChannel = activeVideos
            .Where(v => !string.IsNullOrWhiteSpace(v.EffectiveChannelId))
            .GroupBy(v => v.EffectiveChannelId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);

        var results = new List<LivestreamQueryResult>(identifiers.Count);
        foreach (var channelIdentifier in identifiers)
        {
            if (videosByChannel.TryGetValue(channelIdentifier.ChannelId, out var channelVideos) && channelVideos.Count > 0)
            {
                // Update cached channel info and preferred display name from embedded channel payload.
                var firstChannel = channelVideos[0].Channel;
                if (firstChannel != null)
                {
                    channelCache[channelIdentifier.ChannelId] = firstChannel;
                    channelIdentifier.DisplayName = FormatChannelName(firstChannel, channelIdentifier.DisplayName);
                }

                // Order live broadcasts ahead of upcoming waiting rooms, and sooner waiting rooms ahead of later ones.
                var orderedVideos = channelVideos
                    .OrderByDescending(IsLiveVideo)
                    .ThenByDescending(v => v.LiveViewers ?? 0)
                    .ThenBy(v => v.StartScheduled ?? DateTimeOffset.MaxValue);

                foreach (var video in orderedVideos)
                {
                    results.Add(new LivestreamQueryResult(channelIdentifier)
                    {
                        LivestreamModel = MapMonitoredStreamModel(channelIdentifier, video),
                    });
                }
            }
            else
            {
                if (channelCache.TryGetValue(channelIdentifier.ChannelId, out var cachedChannel))
                    channelIdentifier.DisplayName = FormatChannelName(cachedChannel, channelIdentifier.DisplayName);

                var displayName = channelIdentifier.DisplayName ?? channelIdentifier.ChannelId;
                var cachedOrg = channelCache.TryGetValue(channelIdentifier.ChannelId, out var ch) ? FormatCategory(ch.Org, null) : null;
                results.Add(new LivestreamQueryResult(channelIdentifier)
                {
                    LivestreamModel = new LivestreamModel(channelIdentifier.ChannelId, channelIdentifier)
                    {
                        DisplayName = displayName,
                        Description = "[Offline VTuber channel]",
                        Game = cachedOrg,
                        IsChatDisabled = true,
                    },
                });
            }
        }

        return results;
    }

    private LivestreamModel MapMonitoredStreamModel(ChannelIdentifier channelIdentifier, HolodexVideo video)
    {
        var displayName = FormatChannelName(video.Channel, channelIdentifier.DisplayName ?? channelIdentifier.ChannelId);
        var model = new LivestreamModel(video.Id, channelIdentifier)
        {
            DisplayName = displayName,
        };
        ApplyVideoDetails(model, video);
        return model;
    }

    private LivestreamModel MapTopStreamModel(HolodexVideo video)
    {
        var channelId = video.EffectiveChannelId ?? video.Id;
        if (video.Channel != null && !string.IsNullOrWhiteSpace(video.Channel.Id))
            channelCache[video.Channel.Id] = video.Channel;

        var displayName = FormatChannelName(video.Channel, channelId);
        var channelIdentifier = new ChannelIdentifier(this, channelId)
        {
            DisplayName = displayName,
        };
        var model = new LivestreamModel(video.Id, channelIdentifier)
        {
            DisplayName = displayName,
        };
        ApplyVideoDetails(model, video);
        return model;
    }

    private void ApplyVideoDetails(LivestreamModel model, HolodexVideo video)
    {
        var isLive = IsLiveVideo(video);
        var isUpcoming = !isLive && string.Equals(video.Status, "upcoming", StringComparison.OrdinalIgnoreCase);

        model.Description = FormatStreamTitle(video, isUpcoming);
        model.Game = FormatCategory(video.Channel?.Org, video.TopicId);
        model.GameId = video.TopicId;
        model.Viewers = video.LiveViewers ?? 0;
        model.StartTime = isLive ? (video.StartActual ?? video.StartScheduled ?? video.AvailableAt) : video.StartScheduled;
        model.BroadcasterLanguage = video.Channel?.Lang;
        model.ThumbnailUrls = CreateThumbnails(video.Id);
        model.IsChatDisabled = false;
        model.IsUpcoming = isUpcoming;
        model.Live = isLive;
    }

    private static string FormatStreamTitle(HolodexVideo video, bool isUpcoming)
    {
        var title = video.Title?.Trim() ?? "";
        if (!isUpcoming) return title;

        if (video.StartScheduled is { } scheduled)
        {
            var local = scheduled.ToLocalTime();
            var prefix = $"[Upcoming {local:MMM d HH:mm}] ";
            return prefix + title;
        }

        return "[Upcoming] " + title;
    }

    private string FormatChannelName(HolodexChannel channel, string fallback)
    {
        if (channel == null) return fallback;

        var preferEnglish = settingsHandler.Settings.Holodex.PreferEnglishNames;
        if (preferEnglish && !string.IsNullOrWhiteSpace(channel.EnglishName))
            return channel.EnglishName.Trim();

        if (!string.IsNullOrWhiteSpace(channel.Name))
            return channel.Name.Trim();

        if (!string.IsNullOrWhiteSpace(channel.EnglishName))
            return channel.EnglishName.Trim();

        return fallback;
    }

    private string FormatCategory(string org, string topicId)
    {
        var topic = FormatTopicName(topicId);
        if (!settingsHandler.Settings.Holodex.ShowOrgInCategory || string.IsNullOrWhiteSpace(org))
            return topic;

        var shortOrg = OrgShortNames.TryGetValue(org, out var shortName) ? shortName : org;
        return string.IsNullOrWhiteSpace(topic) ? shortOrg : $"[{shortOrg}] {topic}";
    }

    internal static string FormatTopicName(string topicId)
    {
        if (string.IsNullOrWhiteSpace(topicId)) return null;

        return topicId.Replace('_', ' ');
    }

    private static ThumbnailUrls CreateThumbnails(string videoId)
    {
        if (string.IsNullOrWhiteSpace(videoId)) return null;

        return new ThumbnailUrls
        {
            Large = $"https://i.ytimg.com/vi/{videoId}/hqdefault.jpg",
            Small = $"https://i.ytimg.com/vi/{videoId}/mqdefault.jpg",
        };
    }

    private VodDetails MapVodDetails(HolodexVideo video, bool openInHolodex)
    {
        var singleLineTitle = (video.Title ?? "").Replace("\r\n", " ").Replace('\n', ' ').TrimEnd();
        var isUpcoming = string.Equals(video.Status, "upcoming", StringComparison.OrdinalIgnoreCase);
        var url = openInHolodex
            ? $"{HolodexBaseUrl}watch/{video.Id}"
            : $"{YoutubeBaseUrl}watch?v={video.Id}";

        var descriptionParts = new List<string>();
        var category = FormatCategory(video.Channel?.Org, video.TopicId);
        if (!string.IsNullOrWhiteSpace(category)) descriptionParts.Add(category);
        if (!string.IsNullOrWhiteSpace(video.Description)) descriptionParts.Add(video.Description);
        else if (video.Channel != null)
        {
            var author = FormatChannelName(video.Channel, video.Channel.Name);
            if (!string.IsNullOrWhiteSpace(author)) descriptionParts.Add(author);
        }

        var recordedAt = isUpcoming
            ? (video.StartScheduled ?? video.AvailableAt ?? video.PublishedAt ?? DateTimeOffset.MinValue)
            : (video.AvailableAt ?? video.StartActual ?? video.PublishedAt ?? DateTimeOffset.MinValue);

        return new VodDetails
        {
            Url = url,
            Length = video.Duration > 0 ? TimeSpan.FromSeconds(video.Duration) : TimeSpan.Zero,
            RecordedAt = recordedAt,
            Description = VodDetails.NormalizeDescription(string.Join(" — ", descriptionParts)),
            Title = singleLineTitle,
            PreviewImage = $"https://i.ytimg.com/vi/{video.Id}/hqdefault.jpg",
            IsUpcoming = isUpcoming,
            ApiClient = this,
        };
    }

    private static bool IsLiveVideo(HolodexVideo video) =>
        string.Equals(video?.Status, "live", StringComparison.OrdinalIgnoreCase);

    private static List<HolodexVideo> FilterActiveVideos(
        IEnumerable<HolodexVideo> videos,
        bool includeUpcoming,
        int maxUpcomingHours)
    {
        if (videos == null) return [];

        var now = DateTimeOffset.UtcNow;
        var staleUnstartedCutoff = now.AddHours(-2);
        var maxScheduledCutoff = now.AddHours(Math.Max(1, maxUpcomingHours));
        var result = new List<HolodexVideo>();

        foreach (var video in videos)
        {
            if (video == null || string.IsNullOrWhiteSpace(video.Id)) continue;

            if (IsLiveVideo(video))
            {
                result.Add(video);
                continue;
            }

            if (!includeUpcoming || !string.Equals(video.Status, "upcoming", StringComparison.OrdinalIgnoreCase))
                continue;

            // Match Holodex web client behaviour: hide abandoned waiting rooms > 2h past scheduled start with no actual start,
            // and cap upcoming waiting rooms to the configured horizon.
            if (video.StartActual == null && video.StartScheduled is { } scheduled)
            {
                if (scheduled < staleUnstartedCutoff || scheduled > maxScheduledCutoff)
                    continue;
            }

            result.Add(video);
        }

        return result;
    }

    private (List<string> Orgs, List<string> Topics) PartitionCategories(IEnumerable<string> categories)
    {
        var orgs = new List<string>();
        var topics = new List<string>();
        if (categories == null) return (orgs, topics);

        foreach (var raw in categories)
        {
            var token = raw?.Trim();
            if (string.IsNullOrEmpty(token)) continue;

            if (token.StartsWith("org:", StringComparison.OrdinalIgnoreCase))
            {
                var explicitOrg = token["org:".Length..].Trim();
                if (explicitOrg.Length > 0) orgs.Add(orgLookup.TryGetValue(explicitOrg, out var canonical) ? canonical : explicitOrg);
                continue;
            }

            if (token.StartsWith("topic:", StringComparison.OrdinalIgnoreCase))
            {
                var explicitTopic = token["topic:".Length..].Trim().Replace(' ', '_');
                if (explicitTopic.Length > 0) topics.Add(explicitTopic);
                continue;
            }

            if (orgLookup.TryGetValue(token, out var matchedOrg))
            {
                orgs.Add(matchedOrg);
            }
            else
            {
                topics.Add(token.Replace(' ', '_'));
            }
        }

        return (orgs, topics);
    }

    private async Task<string> ResolveVodChannelId(string input)
    {
        var trimmed = input?.Trim() ?? "";
        var monitored = monitoredChannels.FirstOrDefault(x =>
            x.ChannelId.Equals(trimmed, StringComparison.OrdinalIgnoreCase) ||
            x.DisplayName.IsEqualTo(trimmed));

        if (monitored != null) return monitored.ChannelId;

        foreach (var (id, cached) in channelCache)
        {
            if (cached.Name.IsEqualTo(trimmed) || cached.EnglishName.IsEqualTo(trimmed))
                return id;
        }

        return await ResolveChannelId(trimmed);
    }

    private async Task<string> ResolveChannelId(string rawInput)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
            throw new ArgumentException("Channel identifier cannot be empty.", nameof(rawInput));

        var trimmed = rawInput.Trim();

        // 1. Direct YouTube channel ID (UC...)
        if (ChannelIdRegex.IsMatch(trimmed))
            return trimmed;

        // 2. Holodex or YouTube channel URL containing UC...
        var urlMatch = ChannelUrlRegex.Match(trimmed);
        if (urlMatch.Success)
            return urlMatch.Groups["id"].Value;

        // 3. YouTube @handle URL or @handle
        string handleCandidate = null;
        var handleUrlMatch = YoutubeHandleUrlRegex.Match(trimmed);
        if (handleUrlMatch.Success)
            handleCandidate = handleUrlMatch.Groups["handle"].Value;
        else if (trimmed.StartsWith('@') && trimmed.Length > 1)
            handleCandidate = trimmed[1..];

        if (!string.IsNullOrWhiteSpace(handleCandidate) && youtubeClient != null)
        {
            var ytChannels = await youtubeClient.GetChannelDetailsFromHandle(handleCandidate);
            var ytChannelId = ytChannels?.Items?.FirstOrDefault()?.Id;
            if (!string.IsNullOrWhiteSpace(ytChannelId))
                return ytChannelId;
        }

        // 4. Search Holodex autocomplete for matching VTuber channel
        var searchTerm = handleCandidate ?? trimmed;
        var suggestions = await holodexClient.SearchAutocomplete(searchTerm);
        var channelMatch = suggestions.FirstOrDefault(x =>
            string.Equals(x.Type, "channel", StringComparison.OrdinalIgnoreCase) &&
            !string.IsNullOrWhiteSpace(x.Value));

        if (channelMatch != null)
            return channelMatch.Value;

        // 5. Fallback: try YouTube handle lookup even without leading '@' if available
        if (handleCandidate == null && youtubeClient != null && !trimmed.Contains(' ') && !trimmed.Contains('/'))
        {
            try
            {
                var ytChannels = await youtubeClient.GetChannelDetailsFromHandle(trimmed);
                var ytChannelId = ytChannels?.Items?.FirstOrDefault()?.Id;
                if (!string.IsNullOrWhiteSpace(ytChannelId))
                    return ytChannelId;
            }
            catch (Exception)
            {
                // Ignore fallback failure and report NotFound below.
            }
        }

        throw new HttpRequestWithStatusException(HttpStatusCode.NotFound, $"No Holodex VTuber channel found matching '{rawInput}'.");
    }

    private async Task EnsureMetadataLoaded()
    {
        if (DateTimeOffset.UtcNow < nextMetadataRefresh) return;

        nextMetadataRefresh = DateTimeOffset.UtcNow.AddHours(6);

        try
        {
            var orgsTask = holodexClient.GetOrganizations();
            var topicsTask = IsAuthorized ? holodexClient.GetTopics() : Task.FromResult<List<HolodexTopic>>([]);
            await Task.WhenAll(orgsTask, topicsTask);

            var orgs = orgsTask.Result;
            if (orgs is { Count: > 0 })
            {
                var names = new List<string> { "All Vtubers" };
                foreach (var org in orgs)
                {
                    if (string.IsNullOrWhiteSpace(org?.Name)) continue;

                    orgLookup[org.Name] = org.Name;
                    if (!string.IsNullOrWhiteSpace(org.Short))
                        OrgShortNames.TryAdd(org.Name, org.Short);

                    if (!names.Contains(org.Name, StringComparer.OrdinalIgnoreCase))
                        names.Add(org.Name);
                }

                knownOrganizations = names.ToArray();
            }

            var topics = topicsTask.Result;
            if (topics is { Count: > 0 })
            {
                knownTopics = topics
                    .Where(t => !string.IsNullOrWhiteSpace(t?.Id))
                    .OrderByDescending(t => t.Count)
                    .Select(t => t.Id)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
        }
        catch (Exception)
        {
            // Keep default orgs and retry metadata later if offline.
            nextMetadataRefresh = DateTimeOffset.UtcNow.AddMinutes(5);
        }
    }

    private void SyncApiKey()
    {
        holodexClient.SetApiKey(settingsHandler.Settings.Holodex.ApiKey);
    }
}
