using System.Collections.Generic;
using AssetManagement.Application.Models.Assistant;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Registry
{
    internal static class AssistantV1ToolSchemaBuilder
    {
        public static string ToSchema(JObject properties, IList<string> required = null, JArray oneOf = null)
        {
            var schema = new JObject
            {
                ["type"] = "object",
                ["additionalProperties"] = false,
                ["properties"] = properties
            };

            if (required != null && required.Count > 0)
            {
                schema["required"] = new JArray(required);
            }

            if (oneOf != null && oneOf.Count > 0)
            {
                schema["oneOf"] = oneOf;
            }

            return schema.ToString();
        }

        public static JObject Integer(int minimum, int? maximum, int? defaultValue = null)
        {
            var obj = new JObject
            {
                ["type"] = "integer",
                ["minimum"] = minimum
            };
            if (maximum.HasValue)
            {
                obj["maximum"] = maximum.Value;
            }

            if (defaultValue.HasValue)
            {
                obj["default"] = defaultValue.Value;
            }

            return obj;
        }

        public static JObject StringProp(int? maxLength = null, IList<string> enumValues = null)
        {
            var obj = new JObject { ["type"] = "string" };
            if (maxLength.HasValue)
            {
                obj["maxLength"] = maxLength.Value;
            }

            if (enumValues != null && enumValues.Count > 0)
            {
                obj["enum"] = new JArray(enumValues);
            }

            return obj;
        }

        public static JObject BooleanProp()
        {
            return new JObject { ["type"] = "boolean" };
        }

        public static JObject NumberProp()
        {
            return new JObject { ["type"] = "number" };
        }

        public static JObject AssetStatusEnum()
        {
            return StringProp(enumValues: new[]
            {
                "Requested", "AwaitingApproval", "Ordered", "Received", "InStore", "Assigned",
                "UnderMaintenance", "Damaged", "Lost", "Stolen", "Returned", "Retired", "Disposed"
            });
        }
    }
}