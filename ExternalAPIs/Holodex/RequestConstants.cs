// Notice: Accesses the Holodex v2 API (https://holodex.net, https://docs.holodex.net/),
// provided by Holodex under the Holodex Public License on an "AS IS" BASIS, WITHOUT WARRANTIES
// OR CONDITIONS OF ANY KIND, either express or implied.

namespace ExternalAPIs.Holodex;

public static class RequestConstants
{
    public const string BaseOrigin = "https://holodex.net";
    public const string BaseApiUrl = "https://holodex.net/api/v2";
    public const string ApiKeyHeader = "X-APIKEY";

    public const string UsersLiveEndpoint = BaseApiUrl + "/users/live";
    public const string LiveEndpoint = BaseApiUrl + "/live";
    public const string VideosEndpoint = BaseApiUrl + "/videos";
    public const string ChannelsEndpoint = BaseApiUrl + "/channels";
    public const string TopicsEndpoint = BaseApiUrl + "/topics";
    public const string SearchAutocompleteEndpoint = BaseApiUrl + "/search/autocomplete";
    public const string OrgsStaticEndpoint = BaseOrigin + "/statics/orgs.json";
}
