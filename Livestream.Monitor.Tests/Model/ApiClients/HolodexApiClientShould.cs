using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ExternalAPIs;
using ExternalAPIs.Holodex;
using ExternalAPIs.Holodex.Dto;
using ExternalAPIs.Holodex.Query;
using ExternalAPIs.Youtube;
using ExternalAPIs.Youtube.Dto;
using Livestream.Monitor.Core;
using Livestream.Monitor.Core.Settings;
using Livestream.Monitor.Model.ApiClients;
using Livestream.Monitor.Model.Monitoring;
using NSubstitute;
using Xunit;

namespace Livestream.Monitor.Tests.Model.ApiClients;

public sealed class HolodexApiClientShould
{
    private const string PekoraChannelId = "UC1DCedRgGHBdm81E1llLhOQ";
    private const string SuiseiChannelId = "UC5CwaMl1eIgY8h02uZw7u8A";

    private readonly IHolodexReadonlyClient holodexClient = Substitute.For<IHolodexReadonlyClient>();
    private readonly IYoutubeReadonlyClient youtubeClient = Substitute.For<IYoutubeReadonlyClient>();
    private readonly ISettingsHandler settingsHandler = Substitute.For<ISettingsHandler>();
    private readonly Settings settings = new()
    {
        Holodex =
        {
            ApiKey = "test-holodex-key",
            PreferEnglishNames = true,
            ShowUpcomingStreams = true,
            MaxUpcomingHours = 48,
            ShowOrgInCategory = true,
            OpenInHolodex = false,
        },
    };
    private readonly HolodexApiClient sut;

    public HolodexApiClientShould()
    {
        settingsHandler.Settings.Returns(settings);
        holodexClient.GetOrganizations(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<HolodexOrg>
            {
                new() { Name = "Hololive", Short = "Holo" },
                new() { Name = "Nijisanji", Short = "Niji" },
            }));
        holodexClient.GetTopics(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new List<HolodexTopic>
            {
                new() { Id = "minecraft", Count = 500 },
                new() { Id = "singing", Count = 400 },
            }));

        sut = new HolodexApiClient(holodexClient, settingsHandler, youtubeClient);
    }

    [Fact]
    public async Task ResolveChannelByYoutubeHandleAndFormatEnglishNameAndOrgCategory()
    {
        youtubeClient.GetChannelDetailsFromHandle("usadapekora", Arg.Any<CancellationToken>())
            .Returns(new ChannelsRoot { Items = [new Channel { Id = PekoraChannelId }] });

        var channelDto = new HolodexChannel
        {
            Id = PekoraChannelId,
            Name = "Pekora Ch. 兎田ぺこら",
            EnglishName = "Usada Pekora",
            Org = "Hololive",
            Lang = "ja",
            Photo = "https://yt3.ggpht.com/pekora.jpg",
        };
        holodexClient.GetChannel(PekoraChannelId, Arg.Any<CancellationToken>()).Returns(channelDto);
        holodexClient.GetUsersLive(
                Arg.Is<IReadOnlyCollection<string>>(ids => ids.Contains(PekoraChannelId)),
                Arg.Any<CancellationToken>())
            .Returns(
            [
                new HolodexVideo
                {
                    Id = "liveVideo11",
                    Title = "【Minecraft】Hardcore Survival!",
                    TopicId = "minecraft",
                    Status = "live",
                    LiveViewers = 24500,
                    StartActual = DateTimeOffset.UtcNow.AddMinutes(-30),
                    Channel = channelDto,
                },
            ]);

        var identifier = new ChannelIdentifier(sut, "@usadapekora");
        var results = await sut.AddChannel(identifier);

        Assert.Equal(PekoraChannelId, identifier.ChannelId);
        Assert.Equal("Usada Pekora", identifier.DisplayName);

        var result = Assert.Single(results);
        Assert.True(result.IsSuccess);
        Assert.True(result.LivestreamModel.Live);
        Assert.False(result.LivestreamModel.IsUpcoming);
        Assert.Equal("Usada Pekora", result.LivestreamModel.DisplayName);
        Assert.Equal("[Holo] minecraft", result.LivestreamModel.Game);
        Assert.Equal(24500, result.LivestreamModel.Viewers);
        Assert.True(result.LivestreamModel.SupportsCategoryChangeNotifications);
        Assert.Equal("https://www.youtube.com/watch?v=liveVideo11", await sut.GetStreamUrl(result.LivestreamModel));
        Assert.Equal("https://www.youtube.com/live_chat?v=liveVideo11&dark_theme=1&is_popout=1&from_gaming=1", await sut.GetChatUrl(result.LivestreamModel));

        // Switching to native names and Holodex watch links updates formatting dynamically.
        settings.Holodex.PreferEnglishNames = false;
        settings.Holodex.OpenInHolodex = true;
        var refreshed = await sut.QueryChannels(CancellationToken.None);
        var updated = Assert.Single(refreshed).LivestreamModel;
        Assert.Equal("Pekora Ch. 兎田ぺこら", updated.DisplayName);
        Assert.Equal("https://holodex.net/watch/liveVideo11", await sut.GetStreamUrl(updated));
    }

    [Fact]
    public async Task ResolveChannelThroughHolodexAutocompleteWhenGivenAVtuberName()
    {
        holodexClient.SearchAutocomplete("Hoshimachi Suisei", Arg.Any<CancellationToken>())
            .Returns(
            [
                new HolodexAutocompleteItem { Type = "channel", Value = SuiseiChannelId, Text = "Hoshimachi Suisei" },
            ]);
        holodexClient.GetChannel(SuiseiChannelId, Arg.Any<CancellationToken>())
            .Returns(new HolodexChannel
            {
                Id = SuiseiChannelId,
                Name = "Suisei Channel",
                EnglishName = "Hoshimachi Suisei",
                Org = "Hololive",
            });
        holodexClient.GetUsersLive(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var identifier = new ChannelIdentifier(sut, "Hoshimachi Suisei");
        var results = await sut.AddChannel(identifier);

        Assert.Equal(SuiseiChannelId, identifier.ChannelId);
        var model = Assert.Single(results).LivestreamModel;
        Assert.False(model.Live);
        Assert.False(model.CanOpenStream);
        Assert.Equal("[Offline VTuber channel]", model.Description);
        Assert.Equal("Holo", model.Game);
    }

    [Fact]
    public async Task FilterOutStaleAbandonedWaitingRoomsAndExposeValidUpcomingStreams()
    {
        var channelDto = new HolodexChannel
        {
            Id = SuiseiChannelId,
            Name = "Suisei Channel",
            EnglishName = "Hoshimachi Suisei",
            Org = "Hololive",
        };
        var identifier = new ChannelIdentifier(sut, SuiseiChannelId) { DisplayName = "Hoshimachi Suisei" };
        sut.AddChannelWithoutQuerying(identifier);

        var now = DateTimeOffset.UtcNow;
        holodexClient.GetUsersLive(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                new HolodexVideo
                {
                    Id = "staleRoom11",
                    Title = "Stale unstarted room",
                    Status = "upcoming",
                    StartScheduled = now.AddHours(-3),
                    Channel = channelDto,
                },
                new HolodexVideo
                {
                    Id = "validRoom11",
                    Title = "Singing Frame!",
                    TopicId = "singing",
                    Status = "upcoming",
                    StartScheduled = now.AddHours(2),
                    Channel = channelDto,
                },
                new HolodexVideo
                {
                    Id = "farFuture11",
                    Title = "Next month free chat",
                    Status = "upcoming",
                    StartScheduled = now.AddDays(14),
                    Channel = channelDto,
                },
            ]);

        var results = await sut.QueryChannels(CancellationToken.None);
        var stream = Assert.Single(results).LivestreamModel;
        Assert.Equal("validRoom11", stream.Id);
        Assert.False(stream.Live);
        Assert.True(stream.IsUpcoming);
        Assert.True(stream.CanOpenStream);
        Assert.Contains("Singing Frame!", stream.Description);
        Assert.Equal("[Holo] singing", stream.Game);
        Assert.Equal("https://www.youtube.com/watch?v=validRoom11", await sut.GetStreamUrl(stream));
    }

    [Fact]
    public async Task PartitionOrgsAndTopicsWhenQueryingTopStreams()
    {
        holodexClient.GetLiveStreams(
                Arg.Is<HolodexLiveQuery>(q => q.Org == "Hololive" && q.Topic == "minecraft" && q.Languages.SequenceEqual(new[] { "ja" })),
                Arg.Any<CancellationToken>())
            .Returns(
            [
                new HolodexVideo
                {
                    Id = "topStream01",
                    Title = "Holo Server Collab",
                    TopicId = "minecraft",
                    Status = "live",
                    LiveViewers = 32000,
                    Channel = new HolodexChannel
                    {
                        Id = PekoraChannelId,
                        EnglishName = "Usada Pekora",
                        Org = "Hololive",
                        Lang = "ja",
                    },
                },
            ]);

        var response = await sut.GetTopStreams(new TopStreamQuery
        {
            Skip = 0,
            Take = 15,
            GameNames = ImmutableArray.Create("Hololive", "minecraft"),
            Languages = ImmutableArray.Create("ja"),
        });

        var top = Assert.Single(response.LivestreamModels);
        Assert.Equal("Usada Pekora", top.DisplayName);
        Assert.Equal("[Holo] minecraft", top.Game);
        Assert.Equal(32000, top.Viewers);
        Assert.False(response.HasNextPage);
    }

    [Fact]
    public async Task SupportVideosClipsCollabsAndUpcomingInVodViewer()
    {
        var monitored = new ChannelIdentifier(sut, PekoraChannelId) { DisplayName = "Usada Pekora" };
        sut.AddChannelWithoutQuerying(monitored);

        holodexClient.GetChannelVideos(
                Arg.Is<HolodexChannelVideosQuery>(q => q.ChannelId == PekoraChannelId && q.RelationType == "clips"),
                Arg.Any<CancellationToken>())
            .Returns(
            [
                new HolodexVideo
                {
                    Id = "clipVideo01",
                    Title = "Funny Pekora Clip",
                    Duration = 125,
                    Status = "past",
                    AvailableAt = new DateTimeOffset(2026, 12, 8, 12, 0, 0, TimeSpan.Zero),
                    Channel = new HolodexChannel { Id = "UCclipper", Name = "HoloClipper", Lang = "en" },
                },
            ]);

        holodexClient.GetLiveStreams(
                Arg.Is<HolodexLiveQuery>(q => q.ChannelId == PekoraChannelId && q.Status == "upcoming"),
                Arg.Any<CancellationToken>())
            .Returns(
            [
                new HolodexVideo
                {
                    Id = "waitRoom001",
                    Title = "Evening Stream",
                    Status = "upcoming",
                    StartScheduled = new DateTimeOffset(2026, 12, 9, 21, 0, 0, TimeSpan.Zero),
                    Channel = new HolodexChannel { Id = PekoraChannelId, EnglishName = "Usada Pekora", Org = "Hololive" },
                },
            ]);

        var clips = await sut.GetVods(new VodQuery { StreamDisplayName = "Usada Pekora", VodTypes = ["clips"], Take = 15 });
        var clip = Assert.Single(clips);
        Assert.Equal("https://www.youtube.com/watch?v=clipVideo01", clip.Url);
        Assert.Equal(TimeSpan.FromSeconds(125), clip.Length);
        Assert.False(clip.IsUpcoming);

        var upcoming = await sut.GetVods(new VodQuery { StreamDisplayName = "Usada Pekora", VodTypes = ["upcoming"], Take = 15 });
        var room = Assert.Single(upcoming);
        Assert.Equal("https://www.youtube.com/watch?v=waitRoom001", room.Url);
        Assert.True(room.IsUpcoming);
    }

    [Fact]
    public async Task PromptAndPersistApiKeyDuringAuthorize()
    {
        settings.Holodex.ApiKey = "";
        Assert.False(sut.IsAuthorized);

        var dialogs = Substitute.For<IUserDialogs>();
        dialogs.Confirm(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>()).Returns(false);
        dialogs.Prompt(Arg.Any<string>(), Arg.Any<string>()).Returns("  new-api-key-123  ");

        await sut.Authorize(dialogs);

        Assert.True(sut.IsAuthorized);
        Assert.Equal("new-api-key-123", settings.Holodex.ApiKey);
        settingsHandler.Received(1).SaveSettings();
        holodexClient.Received().SetApiKey("new-api-key-123");
    }
}
