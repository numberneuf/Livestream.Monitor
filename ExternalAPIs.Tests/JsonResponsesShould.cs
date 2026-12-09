using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using ExternalAPIs.GitHub;
using ExternalAPIs.Holodex.Dto;
using ExternalAPIs.Holodex.Query;
using ExternalAPIs.Kick.Dto;
using ExternalAPIs.TwitchTv.Helix.Dto;
using Xunit;

namespace ExternalAPIs.Tests;

public class JsonResponsesShould
{
    [Fact]
    public async Task PreserveTwitchWireNamesNumbersAndTimestamps()
    {
        const string Response = """
            {"data":[{"id":"live","user_id":"42","user_login":"channel_login","user_name":"channel","game_name":"Game",
              "viewer_count":"1234","started_at":"2026-10-08T12:34:56Z","thumbnail_url":"https://example.test/{width}x{height}.jpg"}],
             "pagination":{"cursor":"next"}}
            """;
        var response = await Read<StreamsRoot>(Response);
        var stream = Assert.Single(response.Streams);
        Assert.Equal("42", stream.UserId);
        Assert.Equal("channel_login", stream.UserLogin);
        Assert.Equal("channel", stream.UserName);
        Assert.Equal("Game", stream.GameName);
        Assert.Equal(1234, stream.ViewerCount);
        Assert.Equal("next", response.Pagination.Cursor);
        Assert.Equal(new DateTimeOffset(
            year: 2026,
            month: 10,
            day: 8,
            hour: 12,
            minute: 34,
            second: 56,
            offset: TimeSpan.Zero
        ), stream.StartedAt);
    }

    [Fact]
    public async Task PreserveKickWireNamesAndNullableDates()
    {
        const string Response = """
            {"data":[{"broadcaster_user_id":42,"slug":"channel","stream":{"is_live":true,"start_time":null,"viewer_count":12}}],"message":"OK"}
            """;
        var response = await Read<ChannelsRoot>(Response);
        var channel = Assert.Single(response.Data);
        Assert.Equal(42, channel.BroadcasterUserId);
        Assert.True(channel.Stream.IsLive);
        Assert.Null(channel.Stream.StartTime);
        Assert.Equal(12, channel.Stream.ViewerCount);

        var languages = await Read<List<StreamLanguage>>("""[{"code":"en","name":"English"}]""");
        Assert.Equal(new StreamLanguage("en", "English"), Assert.Single(languages));

        var categories = await Read<ResponseRoot<List<Category>>>("""{"data":[{"id":"42","name":"Games"}]}""");
        var category = Assert.Single(categories.Data);
        Assert.Equal(42, category.Id);
        Assert.Equal("Games", category.Name);
    }

    [Fact]
    public async Task PreserveHolodexWireNamesAndQueryParameters()
    {
        const string VideosJson = """
            [{"id":"dQw4w9WgXcQ","title":"【Minecraft】Building!","type":"stream","topic_id":"minecraft",
              "available_at":"2026-12-09T10:00:00Z","duration":3600,"status":"live",
              "start_scheduled":"2026-12-09T10:00:00Z","start_actual":"2026-12-09T10:01:00Z","live_viewers":15432,
              "channel":{"id":"UC1DCedRgGHBdm81E1llLhOQ","name":"Pekora Ch. 兎田ぺこら","english_name":"Usada Pekora",
                "type":"vtuber","org":"Hololive","lang":"ja","photo":"https://yt3.ggpht.com/photo.jpg","inactive":false}}]
            """;

        var videos = await Read<List<HolodexVideo>>(VideosJson);
        var video = Assert.Single(videos);
        Assert.Equal("dQw4w9WgXcQ", video.Id);
        Assert.Equal("minecraft", video.TopicId);
        Assert.Equal("live", video.Status);
        Assert.Equal(15432, video.LiveViewers);
        Assert.Equal("UC1DCedRgGHBdm81E1llLhOQ", video.EffectiveChannelId);
        Assert.Equal("Usada Pekora", video.Channel.EnglishName);
        Assert.Equal("Hololive", video.Channel.Org);

        var autocomplete = await Read<List<HolodexAutocompleteItem>>(
            """[{"type":"channel","value":"UC1DCedRgGHBdm81E1llLhOQ","text":"Usada Pekora"}]""");
        var item = Assert.Single(autocomplete);
        Assert.Equal("channel", item.Type);
        Assert.Equal("UC1DCedRgGHBdm81E1llLhOQ", item.Value);

        var orgs = await Read<List<HolodexOrg>>("""[{"name":"Hololive","short":"Holo","name_jp":null}]""");
        Assert.Equal("Holo", Assert.Single(orgs).Short);

        var liveQuery = new HolodexLiveQuery
        {
            Org = "Hololive",
            Topic = "minecraft",
            Languages = ["ja", "en"],
            Limit = 16,
            Offset = 15,
            MaxUpcomingHours = 48,
        };
        Assert.Equal("?topic=minecraft&org=Hololive&lang=ja,en&limit=16&offset=15&max_upcoming_hours=48", liveQuery.ToQueryString());
    }

    [Fact]
    public async Task PreserveReleaseWireNames()
    {
        var response = await Read<Release>("""{"tag_name":"2.17.2","name":"Faster startup","html_url":"https://example.test/release","assets":[{"name":"app.exe.br","browser_download_url":"https://example.test/app.exe.br","size":1234,"digest":"sha256:abcd"}]}""");
        Assert.Equal("2.17.2", response.TagName);
        Assert.Equal("Faster startup", response.Name);
        Assert.Equal("https://example.test/release", response.HtmlUrl);
        var asset = Assert.Single(response.Assets);
        Assert.Equal("app.exe.br", asset.Name);
        Assert.Equal("https://example.test/app.exe.br", asset.DownloadUrl);
        Assert.Equal(1234, asset.Size);
        Assert.Equal("sha256:abcd", asset.Digest);
    }

    [Fact]
    public async Task ReportTheStatusOfAFailedResponseWithoutABody()
    {
        var exception = await Assert.ThrowsAsync<HttpRequestWithStatusException>(() => Read<Release>("", HttpStatusCode.ServiceUnavailable));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, exception.StatusCode);
        Assert.Contains("503", exception.Message);
    }

    private static async Task<T> Read<T>(string json, HttpStatusCode statusCode = HttpStatusCode.OK)
    {
        using var client = new HttpClient(new ResponseHandler(json, statusCode));
        return await client.ExecuteRequest<T>("https://example.test/response");
    }

    private sealed class ResponseHandler(string json, HttpStatusCode statusCode) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(statusCode) { Content = new StringContent(json) };
            return Task.FromResult(response);
        }
    }
}
