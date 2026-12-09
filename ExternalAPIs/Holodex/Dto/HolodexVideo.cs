using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ExternalAPIs.Holodex.Dto;

public class HolodexVideo
{
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("title")]
    public string Title { get; set; }

    [JsonPropertyName("type")]
    public string Type { get; set; }

    [JsonPropertyName("topic_id")]
    public string TopicId { get; set; }

    [JsonPropertyName("published_at")]
    public DateTimeOffset? PublishedAt { get; set; }

    [JsonPropertyName("available_at")]
    public DateTimeOffset? AvailableAt { get; set; }

    [JsonPropertyName("duration")]
    public int Duration { get; set; }

    [JsonPropertyName("status")]
    public string Status { get; set; }

    [JsonPropertyName("start_scheduled")]
    public DateTimeOffset? StartScheduled { get; set; }

    [JsonPropertyName("start_actual")]
    public DateTimeOffset? StartActual { get; set; }

    [JsonPropertyName("end_actual")]
    public DateTimeOffset? EndActual { get; set; }

    [JsonPropertyName("live_viewers")]
    public int? LiveViewers { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; }

    [JsonPropertyName("songcount")]
    public int? SongCount { get; set; }

    [JsonPropertyName("channel_id")]
    public string ChannelId { get; set; }

    [JsonPropertyName("channel")]
    public HolodexChannel Channel { get; set; }

    [JsonPropertyName("mentions")]
    public List<HolodexChannel> Mentions { get; set; }

    public string EffectiveChannelId => !string.IsNullOrWhiteSpace(ChannelId) ? ChannelId : Channel?.Id;
}
