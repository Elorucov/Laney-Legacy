using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Elorucov.VkAPI.Helpers {
    // VK API может вернуть объект как массив (пустой причём) в некоторых случаях,
    // что приводит к ошибке загрузки. (поле "files" в видео в историях)
    // Данный класс исправляет этот момент.
    public class DictionaryOrEmptyArrayConverter : JsonConverter<Dictionary<string, string>> {
        public override Dictionary<string, string> ReadJson(
            JsonReader reader,
            Type objectType,
            Dictionary<string, string> existingValue,
            bool hasExistingValue,
            JsonSerializer serializer) {
            var token = JToken.Load(reader);

            switch (token.Type) {
                case JTokenType.Object:
                    return token.ToObject<Dictionary<string, string>>();

                case JTokenType.Array:
                case JTokenType.Null:
                    // Бэкенд прислал [] (или null) вместо объекта
                    return new Dictionary<string, string>();

                default:
                    return new Dictionary<string, string>();
            }
        }

        public override void WriteJson(JsonWriter writer, Dictionary<string, string> value, JsonSerializer serializer) {
            serializer.Serialize(writer, value);
        }
    }
}