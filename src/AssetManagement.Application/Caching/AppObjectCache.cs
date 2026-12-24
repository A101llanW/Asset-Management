using System;
using System.Collections.Concurrent;
using System.Collections.Generic;

namespace AssetManagement.Application.Caching
{
    /// <summary>
    /// In-process object cache replacing HttpRuntime.Cache for library layers on .NET 11.
    /// </summary>
    public static class AppObjectCache
    {
        private static readonly ConcurrentDictionary<string, CacheEntry> Entries = new ConcurrentDictionary<string, CacheEntry>(StringComparer.Ordinal);

        public static T Get<T>(string key) where T : class
        {
            if (string.IsNullOrEmpty(key))
            {
                return null;
            }

            CacheEntry entry;
            if (!Entries.TryGetValue(key, out entry))
            {
                return null;
            }

            if (entry.IsExpired())
            {
                ((ICollection<KeyValuePair<string, CacheEntry>>)Entries)
                    .Remove(new KeyValuePair<string, CacheEntry>(key, entry));
                return null;
            }

            entry.TouchSliding();
            return entry.Value as T;
        }

        public static void SetAbsolute(string key, object value, DateTime expiresAtUtc)
        {
            if (string.IsNullOrEmpty(key) || value == null)
            {
                return;
            }

            Entries[key] = new CacheEntry(value, expiresAtUtc);
        }

        public static void SetSliding(string key, object value, TimeSpan slidingExpiration)
        {
            if (string.IsNullOrEmpty(key) || value == null)
            {
                return;
            }

            Entries[key] = new CacheEntry(value, DateTime.UtcNow.Add(slidingExpiration), slidingExpiration);
        }

        public static void Remove(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return;
            }

            Entries.TryRemove(key, out _);
        }

        public static void RemoveByPrefix(string prefix)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return;
            }

            foreach (var key in Entries.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.Ordinal))
                {
                    Entries.TryRemove(key, out _);
                }
            }
        }

        private sealed class CacheEntry
        {
            public CacheEntry(object value, DateTime? expiresAtUtc, TimeSpan? sliding = null)
            {
                Value = value;
                ExpiresAtUtc = expiresAtUtc;
                Sliding = sliding;
            }

            public object Value { get; }
            public DateTime? ExpiresAtUtc { get; private set; }
            public TimeSpan? Sliding { get; }

            public bool IsExpired()
            {
                return ExpiresAtUtc.HasValue && ExpiresAtUtc.Value <= DateTime.UtcNow;
            }

            public void TouchSliding()
            {
                if (Sliding.HasValue)
                {
                    ExpiresAtUtc = DateTime.UtcNow.Add(Sliding.Value);
                }
            }
        }
    }
}