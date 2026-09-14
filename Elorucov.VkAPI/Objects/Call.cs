using Newtonsoft.Json;
using System;
using System.Collections.Generic;

namespace Elorucov.VkAPI.Objects {
    public sealed class CallParticipants {
        [JsonProperty("list")]
        public List<long> List { get; set; }

        [JsonProperty("count")]
        public int Count { get; set; }
    }

    public sealed class Call {
        [JsonProperty("initiator_id")]
        public long InitiatorId { get; set; }

        [JsonProperty("receiver_id")]
        public long ReceiverId { get; set; }

        [JsonProperty("state")]
        public string State { get; set; }

        [JsonProperty("duration")]
        public int DurationSeconds { get; set; }

        [JsonIgnore]
        public TimeSpan Duration { get { return TimeSpan.FromSeconds(DurationSeconds); } }

        [JsonProperty("video")]
        public bool Video { get; set; }

        [JsonProperty("participants")]
        public CallParticipants Participants { get; set; }
    }

    public sealed class GroupCallInProgress {
        [JsonProperty("initiator_id")]
        public long InitiatorId { get; set; }

        [JsonProperty("participants")]
        public CallParticipants Participants { get; set; }

        [JsonProperty("join_link")]
        public string JoinLink { get; set; }
    }
}