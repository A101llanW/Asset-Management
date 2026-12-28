using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Services.Assistant.Ollama
{
    internal static class OllamaInFlightLease
    {
        private static readonly object Sync = new object();
        private static readonly Dictionary<string, bool> Active = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        public static bool TryAcquire(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return true;
            }

            lock (Sync)
            {
                if (Active.ContainsKey(userId))
                {
                    return false;
                }

                Active[userId] = true;
                return true;
            }
        }

        public static void Release(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return;
            }

            lock (Sync)
            {
                Active.Remove(userId);
            }
        }

        public static bool IsHeld(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                return false;
            }

            lock (Sync)
            {
                return Active.ContainsKey(userId);
            }
        }
    }
}