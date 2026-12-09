using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace ExternalAPIs.Holodex.Query;

public class HolodexLiveQuery
{
    public string ChannelId { get; set; }
    public string Status { get; set; }
    public string Type { get; set; }
    public string Topic { get; set; }
    public string Org { get; set; }
    public List<string> Languages { get; set; } = [];
    public List<string> Includes { get; set; } = [];
    public string Sort { get; set; }
    public string Order { get; set; }
    public int? Limit { get; set; }
    public int? Offset { get; set; }
    public int? MaxUpcomingHours { get; set; }

    public string ToQueryString(bool paginated = false)
    {
        var parameters = new List<string>();

        if (!string.IsNullOrWhiteSpace(ChannelId))
            parameters.Add($"channel_id={Uri.EscapeDataString(ChannelId)}");

        if (!string.IsNullOrWhiteSpace(Status))
            parameters.Add($"status={Uri.EscapeDataString(Status)}");

        if (!string.IsNullOrWhiteSpace(Type))
            parameters.Add($"type={Uri.EscapeDataString(Type)}");

        if (!string.IsNullOrWhiteSpace(Topic))
            parameters.Add($"topic={Uri.EscapeDataString(Topic)}");

        if (!string.IsNullOrWhiteSpace(Org))
            parameters.Add($"org={Uri.EscapeDataString(Org)}");

        if (Languages is { Count: > 0 })
        {
            var langs = string.Join(",", Languages.Where(x => !string.IsNullOrWhiteSpace(x)).Select(Uri.EscapeDataString));
            if (langs.Length > 0)
                parameters.Add($"lang={langs}");
        }

        if (Includes is { Count: > 0 })
        {
            var includes = string.Join(",", Includes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(Uri.EscapeDataString));
            if (includes.Length > 0)
                parameters.Add($"include={includes}");
        }

        if (!string.IsNullOrWhiteSpace(Sort))
            parameters.Add($"sort={Uri.EscapeDataString(Sort)}");

        if (!string.IsNullOrWhiteSpace(Order))
            parameters.Add($"order={Uri.EscapeDataString(Order)}");

        if (Limit.HasValue)
            parameters.Add($"limit={Limit.Value.ToString(CultureInfo.InvariantCulture)}");

        if (Offset.HasValue && Offset.Value > 0)
            parameters.Add($"offset={Offset.Value.ToString(CultureInfo.InvariantCulture)}");

        if (MaxUpcomingHours.HasValue)
            parameters.Add($"max_upcoming_hours={MaxUpcomingHours.Value.ToString(CultureInfo.InvariantCulture)}");

        if (paginated)
            parameters.Add("paginated=true");

        return parameters.Count == 0 ? "" : "?" + string.Join("&", parameters);
    }
}

public class HolodexChannelVideosQuery
{
    public string ChannelId { get; set; }
    public string RelationType { get; set; } = "videos";
    public List<string> Languages { get; set; } = [];
    public List<string> Includes { get; set; } = [];
    public int Limit { get; set; } = 25;
    public int Offset { get; set; }

    public string BuildUrl(bool paginated = false)
    {
        if (string.IsNullOrWhiteSpace(ChannelId))
            throw new ArgumentException("ChannelId must be provided.", nameof(ChannelId));
        if (string.IsNullOrWhiteSpace(RelationType))
            throw new ArgumentException("RelationType must be provided.", nameof(RelationType));

        var parameters = new List<string>
        {
            $"limit={Math.Clamp(Limit, 1, 50).ToString(CultureInfo.InvariantCulture)}",
        };

        if (Offset > 0)
            parameters.Add($"offset={Offset.ToString(CultureInfo.InvariantCulture)}");

        if (Languages is { Count: > 0 })
        {
            var langs = string.Join(",", Languages.Where(x => !string.IsNullOrWhiteSpace(x)).Select(Uri.EscapeDataString));
            if (langs.Length > 0)
                parameters.Add($"lang={langs}");
        }

        if (Includes is { Count: > 0 })
        {
            var includes = string.Join(",", Includes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(Uri.EscapeDataString));
            if (includes.Length > 0)
                parameters.Add($"include={includes}");
        }

        if (paginated)
            parameters.Add("paginated=true");

        return $"{RequestConstants.ChannelsEndpoint}/{Uri.EscapeDataString(ChannelId)}/{Uri.EscapeDataString(RelationType)}?{string.Join("&", parameters)}";
    }
}
