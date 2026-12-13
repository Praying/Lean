/*
 * QUANTCONNECT.COM - Democratizing Finance, Empowering Individuals.
 * Lean Algorithmic Trading Engine v2.0. Copyright 2014 QuantConnect Corporation.
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
*/

using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace QuantConnect.Report
{
    /// <summary>
    /// Removes null values in the <see cref="Result"/> object's x,y values so that
    /// deserialization can occur without exceptions.
    /// </summary>
    /// <typeparam name="T">Result type to deserialize into</typeparam>
    public class NullResultValueTypeJsonConverter<T> : JsonConverter
        where T : Result
    {
        private readonly JsonSerializerSettings _settings;

        /// <summary>
        /// Initialize a new instance of <see cref="NullResultValueTypeJsonConverter{T}"/>
        /// </summary>
        public NullResultValueTypeJsonConverter()
        {
            _settings = new JsonSerializerSettings
            {
                Converters = new List<JsonConverter> { new OrderTypeNormalizingJsonConverter(), new ChartConverter() },
                FloatParseHandling = FloatParseHandling.Decimal
            };
        }

        /// <summary>
        /// Determine if this converter can convert a given type
        /// </summary>
        /// <param name="objectType">Object type to convert</param>
        /// <returns>Always true</returns>
        public override bool CanConvert(Type objectType)
        {
            return objectType.IsAssignableTo(typeof(T));
        }

        /// <summary>
        /// Read Json for conversion
        /// </summary>
        /// <returns>Resulting object</returns>
        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            // Only chart points need null filtering. Stream the rest (especially Orders) directly
            // into the result instead of building and re-serializing a DOM for the entire file.
            return JsonSerializer.CreateDefault(_settings).Deserialize<T>(reader);
        }

        private sealed class ChartConverter : JsonConverter<Chart>
        {
            public override Chart ReadJson(JsonReader reader, Type objectType, Chart existingValue,
                bool hasExistingValue, JsonSerializer serializer)
            {
                if (reader.TokenType == JsonToken.Null)
                {
                    return null;
                }

                var chart = JObject.Load(reader);

                // Deserialization binds Series in any casing, so clean every matching collection
                var seriesCollections = GetProperties(chart, "Series").Select(property => property.Value).OfType<JObject>();
                var seriesObjects = seriesCollections.SelectMany(collection => collection.Properties()).Select(property => property.Value).OfType<JObject>();

                foreach (var series in seriesObjects)
                {
                    RemoveNullPoints(series);
                }

                var result = existingValue ?? new Chart();
                using var chartReader = chart.CreateReader();
                serializer.Populate(chartReader, result);
                return result;
            }

            public override void WriteJson(JsonWriter writer, Chart value, JsonSerializer serializer)
                => throw new NotSupportedException();
        }

        /// <summary>
        /// Write Json; Not implemented
        /// </summary>
        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            throw new NotImplementedException();
        }

        private static void RemoveNullPoints(JObject series)
        {
            // SeriesJsonConverter reads "Values", else "values", and ignores any other casing,
            // so only the array it will read is cleaned up
            var valuesProperty = GetProperty(series, "Values");
            if (valuesProperty == null)
            {
                // The reader requires an array, even for an empty series
                series["Values"] = new JArray();
                return;
            }

            var newValues = new List<JToken>();
            foreach (var entry in valuesProperty.Value)
            {
                if (entry.Type == JTokenType.Null)
                {
                    continue;
                }

                if (entry is JObject jobj &&
                    (jobj["x"] == null || jobj["x"].Type == JTokenType.Null ||
                     jobj["y"] == null || jobj["y"].Type == JTokenType.Null))
                {
                    // null chart point
                    continue;
                }

                if (entry is JArray jArray && jArray.Any(jToken => jToken.Type == JTokenType.Null))
                {
                    // null candlestick
                    continue;
                }

                newValues.Add(entry);
            }

            valuesProperty.Value = JArray.FromObject(newValues);

            if (valuesProperty.Name != "Values" && valuesProperty.Name != "values")
            {
                // Values under another casing are moved to "Values" so the reader finds them
                valuesProperty.Replace(new JProperty("Values", valuesProperty.Value));
            }
        }

        private static IEnumerable<JProperty> GetProperties(JObject jObject, string name)
        {
            return jObject.Properties().Where(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>
        /// Gets the property with the given name, else its lower case name, else the first in any other casing
        /// </summary>
        private static JProperty GetProperty(JObject jObject, string name)
        {
            return jObject.Property(name, StringComparison.Ordinal)
                ?? jObject.Property(name.ToLowerInvariant(), StringComparison.Ordinal)
                ?? jObject.Properties().FirstOrDefault(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
