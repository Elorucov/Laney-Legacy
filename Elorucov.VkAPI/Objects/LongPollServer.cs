using Newtonsoft.Json;
using System.Collections.Generic;

namespace Elorucov.VkAPI.Objects {
    public sealed class LongPollServerInfo {
        [JsonProperty("key")]
        public string Key { get; set; }

        [JsonProperty("server")]
        public string Server { get; set; }

        [JsonProperty("ts")]
        public string TS { get; set; }

        [JsonProperty("pts")]
        public string PTS { get; set; }
    }

    public sealed class LongPollFail {
        [JsonProperty("failed")]
        public int FailCode { get; set; }

        [JsonProperty("ts")]
        public string TS { get; set; }
    }

    public sealed class LongPollResponse {
        [JsonProperty("ts")]
        public string TS { get; set; }

        [JsonProperty("updates")]
        public List<object[]> Updates { get; set; }

        [JsonIgnore]
        public string Raw { get; set; }
    }
}