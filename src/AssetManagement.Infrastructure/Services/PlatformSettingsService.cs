using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using AssetManagement.Application.Contracts;
using AssetManagement.Infrastructure.Persistence;

namespace AssetManagement.Infrastructure.Services
{
    public class PlatformSettingsService : IPlatformSettingsService
    {
        // The web registers this service per request, so the memo removes the 18-45 identical
        // SystemSetting lookups a single page made. The TTL bounds staleness for the long-lived
        // Runner instance. SetSetting clears the memo.
        private static readonly TimeSpan MemoLifetime = TimeSpan.FromSeconds(30);
        private readonly ISqlConnectionFactory _connectionFactory;
        private readonly Dictionary<string, KeyValuePair<DateTime, string>> _memo =
            new Dictionary<string, KeyValuePair<DateTime, string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, KeyValuePair<DateTime, KeyValuePair<bool, string>>> _tryMemo =
            new Dictionary<string, KeyValuePair<DateTime, KeyValuePair<bool, string>>>(StringComparer.OrdinalIgnoreCase);
        private readonly object _memoLock = new object();

        public PlatformSettingsService(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        public string GetSetting(string key, string defaultValue)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return defaultValue;
            }

            var trimmedKey = key.Trim();
            KeyValuePair<DateTime, string> cached;
            lock (_memoLock)
            {
                if (_memo.TryGetValue(trimmedKey, out cached) && cached.Key > DateTime.UtcNow)
                {
                    return cached.Value ?? FallbackSetting(trimmedKey, defaultValue);
                }
            }

            var stored = ReadStoredSetting(trimmedKey);
            if (stored.Key)
            {
                lock (_memoLock)
                {
                    _memo[trimmedKey] = new KeyValuePair<DateTime, string>(DateTime.UtcNow.Add(MemoLifetime), stored.Value);
                }
            }

            return stored.Value ?? FallbackSetting(trimmedKey, defaultValue);
        }

        public bool TryGetSetting(string key, out string value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(key))
            {
                return false;
            }

            var trimmedKey = key.Trim();
            KeyValuePair<DateTime, KeyValuePair<bool, string>> cached;
            lock (_memoLock)
            {
                if (_tryMemo.TryGetValue(trimmedKey, out cached) && cached.Key > DateTime.UtcNow)
                {
                    value = cached.Value.Value;
                    return cached.Value.Key;
                }
            }

            var lookup = ReadStoredRow(trimmedKey);
            if (lookup.Succeeded)
            {
                lock (_memoLock)
                {
                    _tryMemo[trimmedKey] = new KeyValuePair<DateTime, KeyValuePair<bool, string>>(
                        DateTime.UtcNow.Add(MemoLifetime),
                        new KeyValuePair<bool, string>(lookup.Exists, lookup.Value));
                }
            }

            if (!lookup.Succeeded || !lookup.Exists)
            {
                value = null;
                return false;
            }

            value = lookup.Value;
            return true;
        }

        private static string FallbackSetting(string key, string defaultValue)
        {
            var webConfigValue = ConfigurationManager.AppSettings[key];
            return string.IsNullOrWhiteSpace(webConfigValue) ? defaultValue : webConfigValue;
        }

        /// <summary>Key = lookup succeeded (cacheable); Value = non-blank stored value or null.</summary>
        private KeyValuePair<bool, string> ReadStoredSetting(string key)
        {
            var row = ReadStoredRow(key);
            if (!row.Succeeded)
            {
                return new KeyValuePair<bool, string>(false, null);
            }

            if (!row.Exists || string.IsNullOrWhiteSpace(row.Value))
            {
                return new KeyValuePair<bool, string>(true, null);
            }

            return new KeyValuePair<bool, string>(true, row.Value);
        }

        private sealed class StoredRow
        {
            public bool Succeeded;
            public bool Exists;
            public string Value;
        }

        private StoredRow ReadStoredRow(string key)
        {
            try
            {
                using (var connection = _connectionFactory.CreateConnection())
                {
                    connection.Open();
                    using (var command = connection.CreateCommand())
                    {
                        command.CommandText = @"
SELECT TOP 1 [SettingValue]
FROM [SystemSetting]
WHERE [SettingKey] = @SettingKey AND [OrganizationId] IS NULL";
                        AddParameter(command, "@SettingKey", key);
                        using (var reader = command.ExecuteReader())
                        {
                            if (!reader.Read())
                            {
                                return new StoredRow { Succeeded = true, Exists = false, Value = null };
                            }

                            var raw = reader.IsDBNull(0) ? null : Convert.ToString(reader.GetValue(0));
                            return new StoredRow { Succeeded = true, Exists = true, Value = raw };
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine("Platform setting lookup failed for " + key + ": " + ex.Message);
                return new StoredRow { Succeeded = false, Exists = false, Value = null };
            }
        }

        public void SetSetting(string key, string value, string description)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = @"
BEGIN TRANSACTION;
IF EXISTS (SELECT 1 FROM [SystemSetting] WITH (UPDLOCK, HOLDLOCK) WHERE [SettingKey]=@SettingKey AND [OrganizationId] IS NULL)
BEGIN
    UPDATE [SystemSetting]
    SET [SettingValue]=@SettingValue, [Description]=@Description, [UpdatedAt]=GETUTCDATE()
    WHERE [SettingKey]=@SettingKey AND [OrganizationId] IS NULL
END
ELSE
BEGIN
    INSERT INTO [SystemSetting] ([SettingKey],[SettingValue],[Description],[OrganizationId],[CreatedAt],[UpdatedAt])
    VALUES (@SettingKey,@SettingValue,@Description,NULL,GETUTCDATE(),GETUTCDATE())
END
COMMIT TRANSACTION;";
                    AddParameter(command, "@SettingKey", key.Trim());
                    AddParameter(command, "@SettingValue", value ?? string.Empty);
                    AddParameter(command, "@Description", description ?? string.Empty);
                    command.ExecuteNonQuery();
                }
            }

            lock (_memoLock)
            {
                _memo.Clear();
                _tryMemo.Clear();
            }
        }

        public string GetExternalBaseUrl()
        {
            var configured = GetSetting("ExternalBaseUrl", null);
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return configured.Trim().TrimEnd('/');
            }

            return ConfigurationManager.AppSettings["ExternalBaseUrl"];
        }

        private static void AddParameter(IDbCommand command, string name, object value)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }
    }
}
