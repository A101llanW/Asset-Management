using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using AssetManagement.Application.Contracts.Assistant;

namespace AssetManagement.Application.Services.Assistant.SlotFilling
{
    public static class AssistantSlotValueParser
    {
        private static readonly Regex CancelRegex = new Regex(@"^\s*(cancel|never\s+mind|stop)\s*\.?\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex RoomClassCountRegex = new Regex(@"\b(?<count>one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|twenty|\d{1,2})\s+(?<unit>room|rooms|class|classes|stream|streams)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex RoomNameRegex = new Regex(@"\broom\s+(?<name>[\w][\w\s\-]{0,118})\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex ChangeNameRegex = new Regex(@"(?:change|rename)\s+room\s+(?<from>[\w\s\-]+?)\s+to\s+(?<to>[\w\s\-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex TagInitialsRegex = new Regex(@"\b(?:tag\s+initials?|initials?)\s*(?<val>[A-Za-z0-9\-]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex UnderDepartmentRegex = new Regex(@"\bunder\s+(?<parent>.+)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static bool IsCancel(string userText)
        {
            return !string.IsNullOrWhiteSpace(userText) && CancelRegex.IsMatch(userText.Trim());
        }

        public static bool LooksLikeDepartmentCreate(string userText)
        {
            if (string.IsNullOrWhiteSpace(userText))
            {
                return false;
            }

            var lower = userText.ToLowerInvariant();
            return lower.Contains("create") && (lower.Contains("room") || lower.Contains("class") || lower.Contains("stream"));
        }

        public static bool LooksLikeAssetCreate(string userText)
        {
            if (string.IsNullOrWhiteSpace(userText))
            {
                return false;
            }

            var lower = userText.ToLowerInvariant();
            return lower.Contains("create") && lower.Contains("asset");
        }

        public static void ApplyProposal(AssistantSlotState state, AssistantSlotProposal proposal)
        {
            if (state == null || proposal == null)
            {
                return;
            }

            if (proposal.ItemCount.HasValue && proposal.ItemCount.Value > 0)
            {
                SetShared(state, "ItemCount", proposal.ItemCount.Value.ToString(CultureInfo.InvariantCulture));
                EnsureItemRows(state, proposal.ItemCount.Value);
            }

            var unitKind = NormalizeUnitKind(proposal.UnitKind);
            if (!string.IsNullOrWhiteSpace(unitKind))
            {
                SetShared(state, "UnitKind", unitKind);
            }

            if (!string.IsNullOrWhiteSpace(proposal.ParentDepartmentName))
            {
                SetShared(state, "ParentDepartmentText", proposal.ParentDepartmentName.Trim());
            }

            if (!string.IsNullOrWhiteSpace(proposal.YearName))
            {
                SetShared(state, "YearText", proposal.YearName.Trim());
            }

            if (!string.IsNullOrWhiteSpace(proposal.SectionName))
            {
                SetShared(state, "SectionText", proposal.SectionName.Trim());
            }

            if (proposal.Names != null)
            {
                EnsureItemRows(state, Math.Max(state.ItemCount, proposal.Names.Count));
                for (var i = 0; i < proposal.Names.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(proposal.Names[i]))
                    {
                        SetItem(state, i, "Name", NormalizeRoomName(proposal.Names[i]));
                    }
                }
            }

            if (proposal.TagInitials != null)
            {
                for (var i = 0; i < proposal.TagInitials.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(proposal.TagInitials[i]))
                    {
                        SetItem(state, i, "TagInitials", proposal.TagInitials[i].Trim());
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(proposal.AssetName))
            {
                state.ToolName = AssistantSlotToolNames.AssetCreate;
                SetShared(state, "AssetName", proposal.AssetName.Trim());
                SetShared(state, "ItemCount", "1");
                EnsureItemRows(state, 1);
            }

            if (!string.IsNullOrWhiteSpace(proposal.AssetTag))
            {
                SetShared(state, "AssetTag", proposal.AssetTag.Trim());
            }

            if (!string.IsNullOrWhiteSpace(proposal.CategoryName))
            {
                SetShared(state, "CategoryText", proposal.CategoryName.Trim());
            }

            if (!string.IsNullOrWhiteSpace(proposal.AssetTypeName))
            {
                SetShared(state, "AssetTypeText", proposal.AssetTypeName.Trim());
            }

            if (!string.IsNullOrWhiteSpace(proposal.DepartmentName))
            {
                SetShared(state, "DepartmentText", proposal.DepartmentName.Trim());
            }
        }

        public static void ApplyUserText(AssistantSlotState state, string userText)
        {
            if (state == null || string.IsNullOrWhiteSpace(userText))
            {
                return;
            }

            var text = userText.Trim();

            if (state.PendingCandidates != null && state.PendingCandidates.Count > 0)
            {
                var match = state.PendingCandidates.FirstOrDefault(c =>
                    text.Equals(c.Label, StringComparison.OrdinalIgnoreCase)
                    || text.Equals(c.Id, StringComparison.OrdinalIgnoreCase)
                    || c.Label.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);

                if (match != null && !string.IsNullOrWhiteSpace(state.PendingSlotName))
                {
                    if (state.PendingSlotName.StartsWith("Item:", StringComparison.OrdinalIgnoreCase))
                    {
                        var parts = state.PendingSlotName.Split(':');
                        if (parts.Length == 3)
                        {
                            int index;
                            if (int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
                            {
                                SetItem(state, index, parts[2], match.Id);
                                SetItem(state, index, parts[2] + "Label", match.Label);
                            }
                        }
                    }
                    else
                    {
                        SetShared(state, state.PendingSlotName, match.Id);
                        SetShared(state, state.PendingSlotName + "Label", match.Label);
                    }

                    state.PendingSlotName = null;
                    state.PendingCandidates = null;
                    return;
                }
            }

            if (TryApplyPendingSlotAnswer(state, text))
            {
                return;
            }

            var changeMatch = ChangeNameRegex.Match(text);
            if (changeMatch.Success)
            {
                var from = changeMatch.Groups["from"].Value.Trim();
                var to = NormalizeRoomName(changeMatch.Groups["to"].Value);
                for (var i = 0; i < state.ItemValues.Count; i++)
                {
                    string existing;
                    if (state.ItemValues[i].TryGetValue("Name", out existing)
                        && existing.Equals(NormalizeRoomName(from), StringComparison.OrdinalIgnoreCase))
                    {
                        SetItem(state, i, "Name", to);
                        return;
                    }
                }
            }

            var countMatch = RoomClassCountRegex.Match(text);
            if (countMatch.Success)
            {
                var count = ParseCountWord(countMatch.Groups["count"].Value);
                var unit = countMatch.Groups["unit"].Value.ToLowerInvariant();
                if (count > 0)
                {
                    SetShared(state, "ItemCount", count.ToString(CultureInfo.InvariantCulture));
                    EnsureItemRows(state, count);
                }
            }

            var unitKind = NormalizeUnitKind(text);
            if (!string.IsNullOrWhiteSpace(unitKind))
            {
                SetShared(state, "UnitKind", unitKind);
            }

            if (text.IndexOf("standalone", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("no parent", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("independent", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                SetShared(state, "IndependentRoom", "true");
            }

            if (text.IndexOf("under ", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                var under = UnderDepartmentRegex.Match(text);
                if (under.Success)
                {
                    SetShared(state, "ParentDepartmentText", under.Groups["parent"].Value.Trim());
                    SetShared(state, "IndependentRoom", "false");
                }
            }

            var roomMatch = RoomNameRegex.Matches(text);
            if (roomMatch.Count > 0)
            {
                foreach (Match match in roomMatch)
                {
                    var name = NormalizeRoomName(match.Groups["name"].Value);
                    var index = FindNextOpenNameSlot(state);
                    SetItem(state, index, "Name", name);
                }
            }

            var tagMatch = TagInitialsRegex.Match(text);
            if (tagMatch.Success)
            {
                var tag = tagMatch.Groups["val"].Value.Trim();
                for (var i = 0; i < Math.Max(1, state.ItemValues.Count); i++)
                {
                    string existing;
                    if (!state.ItemValues[i].TryGetValue("TagInitials", out existing)
                        || string.IsNullOrWhiteSpace(existing))
                    {
                        SetItem(state, i, "TagInitials", tag);
                        break;
                    }
                }
            }
            else if (!text.Contains(" ") && LooksLikeTagInitials(text) && state.ToolName == AssistantSlotToolNames.DepartmentCreateUnits)
            {
                for (var i = 0; i < state.ItemValues.Count; i++)
                {
                    string existing;
                    if (!state.ItemValues[i].TryGetValue("TagInitials", out existing)
                        || string.IsNullOrWhiteSpace(existing))
                    {
                        SetItem(state, i, "TagInitials", text.Trim());
                        break;
                    }
                }
            }

            if (state.ToolName == AssistantSlotToolNames.AssetCreate)
            {
                if (text.StartsWith("tag ", StringComparison.OrdinalIgnoreCase))
                {
                    SetShared(state, "AssetTag", text.Substring(4).Trim());
                }
            }
        }

        private static bool LooksLikeTagInitials(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 40)
            {
                return false;
            }

            return text.All(c => char.IsLetterOrDigit(c) || c == '-');
        }

        private static int ParseCountWord(string word)
        {
            int numeric;
            if (int.TryParse(word, NumberStyles.Integer, CultureInfo.InvariantCulture, out numeric))
            {
                return numeric;
            }

            switch (word.ToLowerInvariant())
            {
                case "one": return 1;
                case "two": return 2;
                case "three": return 3;
                case "four": return 4;
                case "five": return 5;
                case "six": return 6;
                case "seven": return 7;
                case "eight": return 8;
                case "nine": return 9;
                case "ten": return 10;
                case "eleven": return 11;
                case "twelve": return 12;
                case "thirteen": return 13;
                case "fourteen": return 14;
                case "fifteen": return 15;
                case "sixteen": return 16;
                case "seventeen": return 17;
                case "eighteen": return 18;
                case "nineteen": return 19;
                case "twenty": return 20;
                default: return 0;
            }
        }

        public static bool TryApplyPendingSlotAnswer(AssistantSlotState state, string userText)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.PendingSlotName) || string.IsNullOrWhiteSpace(userText))
            {
                return false;
            }

            if (state.PendingCandidates != null && state.PendingCandidates.Count > 1)
            {
                return false;
            }

            var text = userText.Trim();
            var pending = state.PendingSlotName;

            if (string.Equals(pending, "IndependentRoom", StringComparison.OrdinalIgnoreCase)
                && !LooksLikeIndependentRoomAnswer(text))
            {
                return false;
            }

            if (pending.StartsWith("Item:", StringComparison.OrdinalIgnoreCase))
            {
                var parts = pending.Split(':');
                if (parts.Length != 3)
                {
                    return false;
                }

                int index;
                if (!int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
                {
                    return false;
                }

                var slotName = parts[2];
                var value = FormatPendingItemValue(slotName, text);
                SetItem(state, index, slotName, value);
            }
            else if (IsLookupSlot(pending))
            {
                int id;
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
                {
                    SetShared(state, pending, id.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    SetShared(state, pending + "Text", text);
                    return false;
                }
            }
            else
            {
                ApplyPendingSharedSlot(state, pending, text);
            }

            state.PendingSlotName = null;
            state.PendingCandidates = null;
            return true;
        }

        private static bool IsLookupSlot(string slotName)
        {
            return string.Equals(slotName, "ParentDepartment", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slotName, "Year", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slotName, "Section", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slotName, "Category", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slotName, "AssetType", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slotName, "AssetSubType", StringComparison.OrdinalIgnoreCase)
                || string.Equals(slotName, "Department", StringComparison.OrdinalIgnoreCase);
        }

        private static bool LooksLikeIndependentRoomAnswer(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return false;
            }

            var lower = text.Trim().ToLowerInvariant();
            return lower == "yes"
                || lower == "y"
                || lower == "no"
                || lower == "n"
                || lower == "true"
                || lower == "false"
                || lower == "standalone"
                || lower == "independent"
                || lower.Contains("no parent")
                || lower.Contains("under ");
        }

        private static void ApplyPendingSharedSlot(AssistantSlotState state, string slotName, string text)
        {
            if (string.Equals(slotName, "ItemCount", StringComparison.OrdinalIgnoreCase))
            {
                int count;
                if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out count) && count > 0)
                {
                    SetShared(state, "ItemCount", count.ToString(CultureInfo.InvariantCulture));
                    EnsureItemRows(state, count);
                }
                else
                {
                    SetShared(state, slotName, text);
                }

                return;
            }

            if (string.Equals(slotName, "UnitKind", StringComparison.OrdinalIgnoreCase))
            {
                var kind = NormalizeUnitKind(text);
                SetShared(state, "UnitKind", string.IsNullOrWhiteSpace(kind) ? text.Trim() : kind);
                return;
            }

            if (string.Equals(slotName, "IndependentRoom", StringComparison.OrdinalIgnoreCase))
            {
                if (!LooksLikeIndependentRoomAnswer(text))
                {
                    return;
                }

                var lower = text.ToLowerInvariant();
                var truthy = lower == "yes" || lower == "y" || lower == "true" || lower == "standalone" || lower == "independent";
                SetShared(state, "IndependentRoom", truthy ? "true" : "false");
                return;
            }

            if (string.Equals(slotName, "Name", StringComparison.OrdinalIgnoreCase))
            {
                EnsureItemRows(state, Math.Max(1, state.ItemCount));
                var index = FindNextOpenNameSlot(state);
                SetItem(state, index, "Name", NormalizeRoomName(text));
                return;
            }

            if (string.Equals(slotName, "AssetTag", StringComparison.OrdinalIgnoreCase)
                && text.StartsWith("tag ", StringComparison.OrdinalIgnoreCase))
            {
                SetShared(state, "AssetTag", text.Substring(4).Trim());
                return;
            }

            SetShared(state, slotName, text);
        }

        private static string FormatPendingItemValue(string slotName, string text)
        {
            if (string.Equals(slotName, "Code", StringComparison.OrdinalIgnoreCase))
            {
                return text.Trim().ToUpperInvariant();
            }

            if (string.Equals(slotName, "Name", StringComparison.OrdinalIgnoreCase))
            {
                return NormalizeRoomName(text);
            }

            if (string.Equals(slotName, "TagInitials", StringComparison.OrdinalIgnoreCase))
            {
                return text.Trim();
            }

            return text.Trim();
        }

        private static int FindNextOpenNameSlot(AssistantSlotState state)
        {
            for (var i = 0; i < state.ItemValues.Count; i++)
            {
                string existing;
                if (!state.ItemValues[i].TryGetValue("Name", out existing) || string.IsNullOrWhiteSpace(existing))
                {
                    return i;
                }
            }

            return state.ItemValues.Count;
        }

        public static string NormalizeUnitKind(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return null;
            }

            var lower = text.Trim().ToLowerInvariant();
            if (lower == "room"
                || lower.Contains("teacher")
                || lower.Contains("staff")
                || lower.Contains("office"))
            {
                return "Room";
            }

            if (lower == "class"
                || lower.Contains("student")
                || lower.Contains("classroom")
                || lower.Contains("stream"))
            {
                return "Class";
            }

            return null;
        }

        public static string NormalizeRoomName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return raw;
            }

            var trimmed = raw.Trim();
            if (trimmed.StartsWith("room ", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(5).Trim();
            }

            if (trimmed.Length == 0)
            {
                return trimmed;
            }

            if (Regex.IsMatch(trimmed, @"^[\d][\d\s\-]*$", RegexOptions.CultureInvariant))
            {
                return "Room " + trimmed.Trim();
            }

            return char.ToUpper(trimmed[0], CultureInfo.InvariantCulture)
                + (trimmed.Length > 1 ? trimmed.Substring(1) : string.Empty);
        }

        private static void SetShared(AssistantSlotState state, string key, string value)
        {
            if (string.Equals(key, "ItemCount", StringComparison.OrdinalIgnoreCase))
            {
                int count;
                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out count))
                {
                    state.ItemCount = count;
                }
            }

            state.SharedValues[key] = value;
        }

        private static void SetItem(AssistantSlotState state, int index, string key, string value)
        {
            EnsureItemRows(state, index + 1);
            state.ItemValues[index][key] = value;
        }

        public static void EnsureItemRows(AssistantSlotState state, int count)
        {
            if (state == null || count <= 0)
            {
                return;
            }

            state.ItemCount = Math.Max(state.ItemCount, count);
            while (state.ItemValues.Count < count)
            {
                state.ItemValues.Add(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
            }
        }
    }
}