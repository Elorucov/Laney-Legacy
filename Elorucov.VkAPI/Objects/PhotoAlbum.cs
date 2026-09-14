using Newtonsoft.Json;

namespace Elorucov.VkAPI.Objects {
    public sealed class PhotoAlbum : Album {

        [JsonProperty("size")]
        public int Size { get; set; }
    }
}