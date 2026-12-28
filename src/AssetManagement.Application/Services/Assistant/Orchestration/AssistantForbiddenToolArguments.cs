using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Orchestration
{
    public static class AssistantForbiddenToolArguments
    {
        private static readonly HashSet<string> ForbiddenNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "organizationId",
            "userId",
            "impersonatedByUserId",
            "impersonationStamp",
            "permissions",
            "roleId",
            "organizationWide"
        };

        public static bool ContainsForbiddenKey(string argumentsJson, out string forbiddenKey)
        {
            forbiddenKey = null;
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                return false;
            }

            try
            {
                return Walk(JToken.Parse(argumentsJson), ref forbiddenKey);
            }
            catch
            {
                return false;
            }
        }

        private static bool Walk(JToken token, ref string forbiddenKey)
        {
            if (token is JObject obj)
            {
                foreach (var property in obj.Properties())
                {
                    if (ForbiddenNames.Contains(property.Name))
                    {
                        forbiddenKey = property.Name;
                        return true;
                    }

                    if (Walk(property.Value, ref forbiddenKey))
                    {
                        return true;
                    }
                }

                return false;
            }

            if (token is JArray array)
            {
                foreach (var item in array)
                {
                    if (Walk(item, ref forbiddenKey))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}