using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public static class AssistantToolSchemaGuard
    {
        public static readonly string[] ForbiddenArgumentNames =
        {
            "organizationId",
            "organizationid",
            "userId",
            "userid",
            "impersonatedByUserId",
            "impersonationStamp",
            "permissions",
            "roleId",
            "roleid",
            "organizationWide",
            "organizationwide"
        };

        public static bool TryValidate(string argumentsJson, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(argumentsJson))
            {
                return true;
            }

            try
            {
                var token = JToken.Parse(argumentsJson);
                string violation;
                if (ContainsForbiddenKey(token, out violation))
                {
                    error = "forbidden_argument:" + violation;
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = "invalid_json:" + ex.GetType().Name;
                return false;
            }
        }

        private static bool ContainsForbiddenKey(JToken token, out string violation)
        {
            violation = null;
            if (token == null)
            {
                return false;
            }

            var obj = token as JObject;
            if (obj != null)
            {
                foreach (var property in obj.Properties())
                {
                    if (IsForbidden(property.Name))
                    {
                        violation = property.Name;
                        return true;
                    }

                    if (ContainsForbiddenKey(property.Value, out violation))
                    {
                        return true;
                    }
                }
            }

            var array = token as JArray;
            if (array != null)
            {
                foreach (var child in array)
                {
                    if (ContainsForbiddenKey(child, out violation))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsForbidden(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return false;
            }

            foreach (var forbidden in ForbiddenArgumentNames)
            {
                if (string.Equals(name, forbidden, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }
}