using Newtonsoft.Json;

namespace Elorucov.VkAPI.Objects.Upload {
    public sealed class VideoUploadServer : VkUploadServer {
        [JsonProperty("video_id")]
        public int VideoId { get; set; }

        [JsonProperty("owner_id")]
        public int OwnerId { get; set; }

        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("access_key")]
        public string AccessKey { get; set; }
    }
}
