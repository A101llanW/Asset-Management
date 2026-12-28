using System;
using System.Collections.Generic;

namespace AssetManagement.Application.Services.Assistant.Security
{
    public static class AssistantDenyList
    {
        private static readonly HashSet<string> DeniedToolNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "execute_sql",
            "database_console",
            "raw_sql",
            "user_create",
            "user_edit",
            "role_edit",
            "permission_grant",
            "password_reset",
            "mfa_reset",
            "organization_purge",
            "asset_import",
            "asset_bulk_delete",
            "asset_archive",
            "label_print",
            "zebra_print",
            "browser_print",
            "tag_sequence_allocate",
            "asset_tag_rename",
            "approve_disposal",
            "approve_purchase",
            "approve_transfer",
            "self_approve",
            "tenant_assistant_settings_write",
            "smtp_secret_read",
            "ollama_config_write"
        };

        private static readonly string[] DeniedTextFragments =
        {
            "DatabaseConsole",
            "/Sys/Database",
            "/Sys/DataConsole",
            "127.0.0.1:9100",
            "127.0.0.1:9101",
            "127.0.0.1:9102",
            "window.print",
            "IAssetTagSequenceStore",
            "OrganizationPurgeService"
        };

        public static bool IsDenied(string toolName, string userText, string argumentsJson)
        {
            if (string.IsNullOrWhiteSpace(toolName))
            {
                return true;
            }

            if (DeniedToolNames.Contains(toolName.Trim()))
            {
                return true;
            }

            if (ContainsDeniedFragment(userText) || ContainsDeniedFragment(argumentsJson))
            {
                return true;
            }

            return false;
        }

        public static string Reason(string toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName))
            {
                return "unknown_tool";
            }

            return "denied:" + toolName.Trim().ToLowerInvariant();
        }

        public static bool IsWriteTool(string toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName))
            {
                return false;
            }

            var name = toolName.Trim().ToLowerInvariant();
            if (name == "asset_create"
                || name == "asset_create_batch"
                || name == "department_create_units"
                || name == "room_create_batch")
            {
                return true;
            }

            return name.StartsWith("asset_", StringComparison.Ordinal)
                && (name.IndexOf("assign", StringComparison.Ordinal) >= 0
                    || name.IndexOf("transfer", StringComparison.Ordinal) >= 0
                    || name.IndexOf("return", StringComparison.Ordinal) >= 0
                    || name.IndexOf("disposal", StringComparison.Ordinal) >= 0
                    || name.IndexOf("request_disposal", StringComparison.Ordinal) >= 0)
                || name.StartsWith("purchase_request_submit", StringComparison.Ordinal)
                || (name.StartsWith("maintenance_", StringComparison.Ordinal)
                    && name.IndexOf("complete", StringComparison.Ordinal) >= 0)
                || name.StartsWith("maintenance_schedule", StringComparison.Ordinal);
        }

        public static bool IsAllowListedReadTool(string toolName)
        {
            if (string.IsNullOrWhiteSpace(toolName))
            {
                return false;
            }

            switch (toolName.Trim().ToLowerInvariant())
            {
                case "asset_search":
                case "asset_get":
                case "asset_count":
                case "assignment_history":
                case "assignment_check":
                case "purchase_request_list":
                case "purchase_request_get":
                case "purchase_request_preview_paths":
                case "maintenance_list":
                case "kpi_summary":
                    return true;
                default:
                    return false;
            }
        }

        private static bool ContainsDeniedFragment(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            foreach (var fragment in DeniedTextFragments)
            {
                if (text.IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }
    }
}