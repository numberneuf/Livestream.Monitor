using System;
using System.Collections.Generic;
using System.Linq;
using ExternalAPIs.Holodex;
using ExternalAPIs.Kick;
using ExternalAPIs.TwitchTv.Helix;
using ExternalAPIs.Youtube;
using Livestream.Monitor.Core;
using Livestream.Monitor.Core.Settings;

namespace Livestream.Monitor.Model.ApiClients
{
    public class ApiClientFactory : IApiClientFactory
    {
        private readonly TwitchApiClient twitchApiClient;
        private readonly YoutubeApiClient youtubeApiClient;
        private readonly KickApiClient kickApiClient;
        private readonly HolodexApiClient holodexApiClient;

        private readonly List<IApiClient> apiClients = new();

        public ApiClientFactory(ISettingsHandler settingsHandler, string cachePath)
        {
            if (settingsHandler == null) throw new ArgumentNullException(nameof(settingsHandler));

            twitchApiClient = new TwitchApiClient(new TwitchTvHelixHelixReadonlyClient(), settingsHandler);
            var cacheHandler = new CacheHandler(cachePath);
            var youtubeReadonlyClient = new YoutubeReadonlyClient();
            youtubeApiClient = new YoutubeApiClient(youtubeReadonlyClient, cacheHandler);
            kickApiClient = new KickApiClient(new KickReadonlyClient(), cacheHandler);
            holodexApiClient = new HolodexApiClient(new HolodexReadonlyClient(), settingsHandler, youtubeReadonlyClient);

            apiClients.Add(twitchApiClient);
            apiClients.Add(holodexApiClient);
            apiClients.Add(youtubeApiClient);
            apiClients.Add(kickApiClient);
        }

        public T Get<T>() where T : IApiClient
        {
            var apiClient = apiClients.FirstOrDefault(x => x.GetType() == typeof (T));
            if (apiClient == null)
                throw new ArgumentException($"{typeof(T).Name} is not a stream provider.");

            return (T) apiClient;
        }

        public IEnumerable<IApiClient> GetAll()
        {
            return apiClients;
        }

        public IApiClient GetByName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentNullException(nameof(name));

            switch (name)
            {
                case YoutubeApiClient.API_NAME:
                    return youtubeApiClient;
                case TwitchApiClient.API_NAME:
                    return twitchApiClient;
                case KickApiClient.API_NAME:
                    return kickApiClient;
                case HolodexApiClient.API_NAME:
                    return holodexApiClient;
                default:
                    return null;
            }
        }
    }
}