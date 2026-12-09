using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace ExternalAPIs.Holodex.Dto;

public class HolodexPaginatedVideos
{
    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("items")]
    public List<HolodexVideo> Items { get; set; } = [];
}

public class HolodexAutocompleteItem
{
    [JsonPropertyName("type")]
    public string Type { get; set; }

    [JsonPropertyName("value")]
    public string Value { get; set; }

    [JsonPropertyName("text")]
    public string Text { get; set; }
}

public class HolodexOrg
{
    [JsonPropertyName("name")]
    public string Name { get; set; }

    [JsonPropertyName("short")]
    public string Short { get; set; }

    [JsonPropertyName("name_jp")]
    public string NameJp { get; set; }
}

public class HolodexTopic
{
    [JsonPropertyName("id")]
    public string Id { get; set; }

    [JsonPropertyName("count")]
    public int Count { get; set; }
}
