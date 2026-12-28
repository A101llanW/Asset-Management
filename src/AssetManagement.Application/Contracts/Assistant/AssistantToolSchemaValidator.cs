using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Contracts.Assistant
{
    public static class AssistantToolSchemaValidator
    {
        public static AssistantToolResult Validate(string parametersJsonSchema, string argumentsJson)
        {
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                argumentsJson = "{}";
            }

            JToken argsToken;
            try
            {
                argsToken = JToken.Parse(argumentsJson);
            }
            catch
            {
                return AssistantToolResult.Fail(AssistantToolResultCode.Invalid, "Arguments must be valid JSON.");
            }

            if (argsToken.Type != JTokenType.Object)
            {
                return AssistantToolResult.Fail(AssistantToolResultCode.Invalid, "Arguments must be a JSON object.");
            }

            var forbidden = FindForbiddenProperty(argsToken);
            if (forbidden != null)
            {
                return AssistantToolResult.Fail(
                    AssistantToolResultCode.Invalid,
                    "Argument '" + forbidden + "' is not allowed.");
            }

            JObject schema;
            try
            {
                schema = JObject.Parse(parametersJsonSchema);
            }
            catch
            {
                return AssistantToolResult.Fail(AssistantToolResultCode.Invalid, "Tool parameter schema is invalid.");
            }

            var error = ValidateObject((JObject)argsToken, schema, schema);
            if (error != null)
            {
                return AssistantToolResult.Fail(AssistantToolResultCode.Invalid, error);
            }

            return AssistantToolResult.Ok((JObject)argsToken);
        }

        public static string FindForbiddenProperty(JToken token)
        {
            if (token == null)
            {
                return null;
            }

            if (token.Type == JTokenType.Object)
            {
                foreach (var property in ((JObject)token).Properties())
                {
                    if (AssistantForbiddenArgumentNames.IsForbidden(property.Name))
                    {
                        return property.Name;
                    }

                    var nested = FindForbiddenProperty(property.Value);
                    if (nested != null)
                    {
                        return nested;
                    }
                }
            }
            else if (token.Type == JTokenType.Array)
            {
                foreach (var item in (JArray)token)
                {
                    var nested = FindForbiddenProperty(item);
                    if (nested != null)
                    {
                        return nested;
                    }
                }
            }

            return null;
        }

        private static string ValidateObject(JObject instance, JObject schema, JObject rootSchema)
        {
            if (instance == null)
            {
                return "Expected a JSON object.";
            }

            schema = ResolveSchema(schema, rootSchema);
            if (schema == null)
            {
                return "Tool parameter schema is invalid.";
            }

            var oneOfEarly = schema["oneOf"] as JArray;
            if (oneOfEarly != null && oneOfEarly.Count > 0)
            {
                return ValidateOneOfRequired(instance, schema);
            }

            var additionalProperties = schema["additionalProperties"];
            if (additionalProperties != null && additionalProperties.Type == JTokenType.Boolean
                && !additionalProperties.Value<bool>())
            {
                var properties = schema["properties"] as JObject;
                if (properties != null)
                {
                    foreach (var prop in instance.Properties())
                    {
                        if (properties[prop.Name] == null)
                        {
                            return "Unknown property '" + prop.Name + "'.";
                        }
                    }
                }
            }

            var required = schema["required"] as JArray;
            if (required != null)
            {
                foreach (var req in required)
                {
                    var name = req.Type == JTokenType.String ? req.Value<string>() : null;
                    if (string.IsNullOrEmpty(name))
                    {
                        continue;
                    }

                    if (instance.Property(name) == null || instance[name].Type == JTokenType.Null)
                    {
                        return "Missing required property '" + name + "'.";
                    }
                }
            }

            var schemaProperties = schema["properties"] as JObject;
            if (schemaProperties == null)
            {
                return null;
            }

            foreach (var prop in instance.Properties())
            {
                var propSchemaToken = schemaProperties[prop.Name];
                if (propSchemaToken == null)
                {
                    continue;
                }

                var propSchema = ResolveSchema(propSchemaToken as JObject ?? new JObject(), rootSchema);
                var propError = ValidateValue(prop.Value, propSchema, rootSchema, prop.Name);
                if (propError != null)
                {
                    return propError;
                }
            }

            return ValidateOneOfRequired(instance, schema);
        }

        private static string ValidateOneOfRequired(JObject instance, JObject schema)
        {
            var oneOf = schema["oneOf"] as JArray;
            if (oneOf == null || oneOf.Count == 0)
            {
                return null;
            }

            var matched = 0;
            string lastError = null;
            foreach (var branch in oneOf)
            {
                var branchSchema = ResolveSchema(branch as JObject, schema);
                if (branchSchema == null)
                {
                    continue;
                }

                var clone = (JObject)instance.DeepClone();
                var error = ValidateObject(clone, branchSchema, schema);
                if (error == null)
                {
                    matched++;
                }
                else
                {
                    lastError = error;
                }
            }

            if (matched == 1)
            {
                return null;
            }

            if (matched == 0)
            {
                return lastError ?? "Arguments do not match any allowed shape.";
            }

            return "Arguments are ambiguous.";
        }

        private static string ValidateValue(JToken value, JObject schema, JObject rootSchema, string path)
        {
            if (schema == null)
            {
                return null;
            }

            schema = ResolveSchema(schema, rootSchema);
            if (value == null || value.Type == JTokenType.Null)
            {
                return null;
            }

            var typeArray = schema["type"];
            if (typeArray != null && typeArray.Type == JTokenType.Array)
            {
                foreach (var t in (JArray)typeArray)
                {
                    if (TokenMatchesType(value, t.Value<string>()))
                    {
                        return ValidateTypedValue(value, schema, rootSchema, path);
                    }
                }

                return "Property '" + path + "' has an invalid type.";
            }

            var type = schema["type"]?.Value<string>();
            if (!string.IsNullOrEmpty(type) && !TokenMatchesType(value, type))
            {
                return "Property '" + path + "' has an invalid type.";
            }

            return ValidateTypedValue(value, schema, rootSchema, path);
        }

        private static string ValidateTypedValue(JToken value, JObject schema, JObject rootSchema, string path)
        {
            var type = schema["type"]?.Value<string>();
            if (type == "object" && value.Type == JTokenType.Object)
            {
                return ValidateObject((JObject)value, schema, rootSchema);
            }

            if (type == "array" && value.Type == JTokenType.Array)
            {
                var items = schema["items"] as JObject;
                var maxItems = schema["maxItems"]?.Value<int?>();
                var array = (JArray)value;
                if (maxItems.HasValue && array.Count > maxItems.Value)
                {
                    return "Property '" + path + "' exceeds maximum item count of " + maxItems.Value.ToString(CultureInfo.InvariantCulture) + ".";
                }

                if (items != null)
                {
                    var itemSchema = ResolveSchema(items, rootSchema);
                    for (var i = 0; i < array.Count; i++)
                    {
                        var itemError = ValidateValue(array[i], itemSchema, rootSchema, path + "[" + i.ToString(CultureInfo.InvariantCulture) + "]");
                        if (itemError != null)
                        {
                            return itemError;
                        }
                    }
                }

                return null;
            }

            if (type == "string" && value.Type == JTokenType.String)
            {
                var s = value.Value<string>();
                var maxLength = schema["maxLength"]?.Value<int?>();
                if (maxLength.HasValue && s != null && s.Length > maxLength.Value)
                {
                    return "Property '" + path + "' exceeds maximum length.";
                }

                var enumValues = schema["enum"] as JArray;
                if (enumValues != null && enumValues.Count > 0)
                {
                    if (!enumValues.Any(e => string.Equals(e.Value<string>(), s, StringComparison.Ordinal)))
                    {
                        return "Property '" + path + "' has an invalid value.";
                    }
                }

                return null;
            }

            if (type == "integer" && (value.Type == JTokenType.Integer || value.Type == JTokenType.Float))
            {
                if (!IsIntegerToken(value))
                {
                    return "Property '" + path + "' must be an integer.";
                }

                var intValue = value.Value<long>();
                var minimum = schema["minimum"]?.Value<long?>();
                var maximum = schema["maximum"]?.Value<long?>();
                if (minimum.HasValue && intValue < minimum.Value)
                {
                    return "Property '" + path + "' is below the minimum allowed value.";
                }

                if (maximum.HasValue && intValue > maximum.Value)
                {
                    return "Property '" + path + "' exceeds the maximum allowed value.";
                }

                return null;
            }

            if (type == "boolean" && (value.Type == JTokenType.Boolean))
            {
                return null;
            }

            if (type == "number" && (value.Type == JTokenType.Integer || value.Type == JTokenType.Float))
            {
                return null;
            }

            return null;
        }

        private static bool TokenMatchesType(JToken value, string type)
        {
            if (string.IsNullOrEmpty(type))
            {
                return true;
            }

            switch (type)
            {
                case "object":
                    return value.Type == JTokenType.Object;
                case "array":
                    return value.Type == JTokenType.Array;
                case "string":
                    return value.Type == JTokenType.String;
                case "integer":
                    return value.Type == JTokenType.Integer || (value.Type == JTokenType.Float && IsIntegerToken(value));
                case "number":
                    return value.Type == JTokenType.Integer || value.Type == JTokenType.Float;
                case "boolean":
                    return value.Type == JTokenType.Boolean;
                default:
                    return true;
            }
        }

        private static bool IsIntegerToken(JToken value)
        {
            if (value.Type == JTokenType.Integer)
            {
                return true;
            }

            if (value.Type != JTokenType.Float)
            {
                return false;
            }

            var d = value.Value<double>();
            return Math.Abs(d - Math.Round(d)) < 0.0000001;
        }

        private static JObject ResolveSchema(JObject schema, JObject rootSchema)
        {
            if (schema == null)
            {
                return null;
            }

            var reference = schema["$ref"]?.Value<string>();
            if (!string.IsNullOrEmpty(reference) && reference.StartsWith("#/", StringComparison.Ordinal))
            {
                var parts = reference.Substring(2).Split('/');
                JToken current = rootSchema;
                foreach (var part in parts)
                {
                    if (current == null)
                    {
                        return schema;
                    }

                    current = current[part];
                }

                return current as JObject ?? schema;
            }

            return schema;
        }
    }
}