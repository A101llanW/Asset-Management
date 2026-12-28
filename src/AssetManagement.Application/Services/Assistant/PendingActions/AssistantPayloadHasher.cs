using System;
using System.Security.Cryptography;
using System.Text;

namespace AssetManagement.Application.Services.Assistant.PendingActions
{
    public static class AssistantPayloadHasher
    {
        public static string HashSha256Hex(string canonicalText)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(canonicalText ?? string.Empty));
                return ToHex(bytes);
            }
        }

        public static string HashToken(byte[] rawToken)
        {
            if (rawToken == null || rawToken.Length == 0)
            {
                throw new ArgumentException("Token bytes are required.");
            }

            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(rawToken);
                return ToHex(bytes);
            }
        }

        private static string ToHex(byte[] bytes)
        {
            var builder = new StringBuilder(bytes.Length * 2);
            for (var i = 0; i < bytes.Length; i++)
            {
                builder.Append(bytes[i].ToString("x2"));
            }

            return builder.ToString();
        }
    }
}