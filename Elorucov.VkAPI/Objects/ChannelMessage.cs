using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace Elorucov.VkAPI.Objects {
    public sealed class ChannelInfo {
        [JsonProperty("title")]
        public string Title { get; set; }

        [JsonProperty("photo_base")]
        public string PhotoBase { get; set; }
    }

    public sealed class ChannelMessageCounters {
        [JsonProperty("reactions")]
        public WallPostLikes Reactions { get; set; }

        [JsonProperty("comments")]
        public WallPostCounter Comments { get; set; }

        [JsonProperty("views")]
        public WallPostCounter Views { get; set; }
    }

    public sealed class ChannelPayload {
        [JsonProperty("signer_id")]
        public long SignerId { get; set; }

        [JsonProperty("geo")]
        public Geo Geo { get; set; }

        [JsonProperty("counters")]
        public ChannelMessageCounters Counters { get; set; }

        [JsonProperty("is_deleted")]
        public bool IsDeleted { get; set; }
    }

    public sealed class ChannelMessage {
        [JsonProperty("channel_id")]
        public long ChannelId { get; set; }

        [JsonProperty("cmid")]
        public int CMID { get; set; }

        [JsonProperty("time")]
        public long TimeUnix { get; set; }

        public DateTime Date { get { return DateTimeOffset.FromUnixTimeSeconds(TimeUnix).DateTime.ToLocalTime(); } }

        [JsonProperty("text")]
        public string Text { get; set; }

        [JsonProperty("channel_info")]
        public ChannelInfo ChannelInfo { get; set; }

        [JsonProperty("cm_payload")]
        public ChannelPayload Payload { get; set; }

        [JsonProperty("attachments")]
        public List<Attachment> Attachments { get; set; } = new List<Attachment>();

        [JsonProperty("format_data")]
        public MessageFormatData FormatData { get; set; }
    }
}
