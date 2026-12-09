using System.Collections.Generic;
using System.Text.Json.Serialization;
using Helix = ExternalAPIs.TwitchTv.Helix.Dto;
using HolodexDto = ExternalAPIs.Holodex.Dto;
using KickDto = ExternalAPIs.Kick.Dto;
using YouTube = ExternalAPIs.Youtube.Dto;

namespace ExternalAPIs;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(Helix.FollowedChannelsRoot))]
[JsonSerializable(typeof(Helix.GamesRoot))]
[JsonSerializable(typeof(Helix.StreamsRoot))]
[JsonSerializable(typeof(Helix.TopCategoriesRoot))]
[JsonSerializable(typeof(Helix.UsersRoot))]
[JsonSerializable(typeof(Helix.VideosRoot))]
internal partial class HelixJson : JsonSerializerContext;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(KickDto.ChannelsRoot))]
[JsonSerializable(typeof(KickDto.LivestreamsRoot))]
[JsonSerializable(typeof(KickDto.ResponseRoot<List<KickDto.User>>))]
[JsonSerializable(typeof(KickDto.ResponseRoot<List<KickDto.Category>>))]
[JsonSerializable(typeof(List<StreamLanguage>))]
internal partial class KickJson : JsonSerializerContext;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(YouTube.ChannelsRoot))]
[JsonSerializable(typeof(YouTube.PlaylistItemsRoot))]
[JsonSerializable(typeof(YouTube.VideosRoot))]
internal partial class YouTubeJson : JsonSerializerContext;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(HolodexDto.HolodexChannel))]
[JsonSerializable(typeof(HolodexDto.HolodexVideo))]
[JsonSerializable(typeof(HolodexDto.HolodexPaginatedVideos))]
[JsonSerializable(typeof(List<HolodexDto.HolodexVideo>))]
[JsonSerializable(typeof(List<HolodexDto.HolodexChannel>))]
[JsonSerializable(typeof(List<HolodexDto.HolodexAutocompleteItem>))]
[JsonSerializable(typeof(List<HolodexDto.HolodexOrg>))]
[JsonSerializable(typeof(List<HolodexDto.HolodexTopic>))]
internal partial class HolodexJson : JsonSerializerContext;

[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(GitHub.Release))]
internal partial class GitHubJson : JsonSerializerContext;
