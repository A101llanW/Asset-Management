using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public static class AssistantRoleAllowList
    {
        public static bool IsRoleAllowed(string allowedRoleIdsJson, int? roleId)
        {
            if (!roleId.HasValue || roleId.Value <= 0)
            {
                return false;
            }

            var ids = ParseRoleIds(allowedRoleIdsJson);
            if (ids.Count == 0)
            {
                return false;
            }

            return ids.Contains(roleId.Value);
        }

        private static HashSet<int> ParseRoleIds(string allowedRoleIdsJson)
        {
            var result = new HashSet<int>();
            if (string.IsNullOrWhiteSpace(allowedRoleIdsJson))
            {
                return result;
            }

            try
            {
                var token = JToken.Parse(allowedRoleIdsJson);
                var array = token as JArray;
                if (array == null)
                {
                    return result;
                }

                foreach (var item in array)
                {
                    int id = 0;
                    if (item.Type == JTokenType.Integer)
                    {
                        id = item.Value<int>();
                    }
                    else if (item.Type == JTokenType.String)
                    {
                        if (!int.TryParse(item.Value<string>(), out id))
                        {
                            continue;
                        }
                    }
                    else
                    {
                        continue;
                    }

                    if (id > 0)
                    {
                        result.Add(id);
                    }
                }
            }
            catch (JsonException)
            {
            }

            return result;
        }
    }
}