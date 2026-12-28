using System;
using System.Security.Cryptography;
using System.Text;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public static class AssistantImpersonationStamp
    {
        public const string None = "none";

        public static string Normalize(string stamp)
        {
            return string.IsNullOrWhiteSpace(stamp) ? None : stamp.Trim();
        }

        public static bool IsRequestActive(ImpersonationRequest request)
        {
            if (request == null)
            {
                return false;
            }

            if (request.Status != ImpersonationRequestStatus.Active
                && request.Status != ImpersonationRequestStatus.Approved)
            {
                return false;
            }

            if (request.ExpiryDate.HasValue && request.ExpiryDate.Value < DateTime.UtcNow)
            {
                return false;
            }

            return true;
        }

        public static string Compute(int requestId, int organizationId, long expiryUtcTicks, string adminUserId)
        {
            var input = requestId + "|" + organizationId + "|" + expiryUtcTicks + "|" + (adminUserId ?? string.Empty);
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
                var builder = new StringBuilder(hash.Length * 2);
                foreach (var b in hash)
                {
                    builder.Append(b.ToString("x2"));
                }

                return builder.ToString();
            }
        }
    }
}