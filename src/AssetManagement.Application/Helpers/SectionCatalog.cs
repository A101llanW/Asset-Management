using System;
using System.Collections.Generic;
using System.Linq;
using AssetManagement.Domain.Entities;

namespace AssetManagement.Application.Helpers
{
    /// <summary>
    /// Migration 116: the company's own sections (OrganizationSection rows of ONE company), with the lookups every screen
    /// needs: display order, labels ("Senior School / O levels"), a section plus its sub-groups, tag prefixes and the
    /// section a unit belongs to. Nothing here knows any section name: every company defines its own (a new company has none).
    /// </summary>
    public sealed class SectionCatalog
    {
        public const string LabelSeparator = " / ";
        public const string NoSectionLabel = "School-wide (no section)";

        private readonly IList<OrganizationSection> _all;
        private readonly Dictionary<int, OrganizationSection> _byId;

        public SectionCatalog(IEnumerable<OrganizationSection> sections)
        {
            _all = (sections ?? Enumerable.Empty<OrganizationSection>()).Where(x => x != null).ToList();
            _byId = new Dictionary<int, OrganizationSection>();
            foreach (var section in _all)
            {
                _byId[section.Id] = section;
            }
        }

        public static readonly SectionCatalog Empty = new SectionCatalog(null);

        /// <summary>True when the company has at least one ACTIVE section; screens hide every section control otherwise.</summary>
        public bool HasActiveSections
        {
            get { return _all.Any(x => x.IsActive); }
        }

        public IList<OrganizationSection> All
        {
            get { return _all; }
        }

        public OrganizationSection Get(int? id)
        {
            OrganizationSection section;
            return id.HasValue && _byId.TryGetValue(id.Value, out section) ? section : null;
        }

        /// <summary>Top-level sections first by DisplayOrder then name, each followed by its sub-groups (same rule).</summary>
        public IList<OrganizationSection> Ordered(bool activeOnly)
        {
            var result = new List<OrganizationSection>();
            var pool = _all.Where(x => !activeOnly || x.IsActive).ToList();
            var topLevel = pool.Where(x => !x.ParentSectionId.HasValue || Get(x.ParentSectionId) == null).ToList();
            foreach (var top in Sort(topLevel))
            {
                result.Add(top);
                result.AddRange(Sort(pool.Where(x => x.ParentSectionId == top.Id)));
            }

            return result;
        }

        /// <summary>Sub-groups of a section (one level), in display order.</summary>
        public IList<OrganizationSection> Children(int sectionId, bool activeOnly)
        {
            return Sort(_all.Where(x => x.ParentSectionId == sectionId && (!activeOnly || x.IsActive))).ToList();
        }

        /// <summary>"Senior School / O levels" for a sub-group, the name for a top-level section, null when unknown.</summary>
        public string Label(int? sectionId)
        {
            var section = Get(sectionId);
            if (section == null)
            {
                return null;
            }

            var parent = Get(section.ParentSectionId);
            return parent == null ? section.Name : parent.Name + LabelSeparator + section.Name;
        }

        /// <summary>Label, or <see cref="NoSectionLabel"/> for a unit with no (known) section.</summary>
        public string LabelOrNone(int? sectionId)
        {
            return Label(sectionId) ?? NoSectionLabel;
        }

        /// <summary>The section and, when it is a top-level section, all of its sub-groups (filters "section or sub-group").</summary>
        public IList<int> ExpandIds(int sectionId)
        {
            var result = new List<int> { sectionId };
            result.AddRange(_all.Where(x => x.ParentSectionId == sectionId).Select(x => x.Id));
            return result.Distinct().ToList();
        }

        /// <summary>The top-level section of a section or sub-group (itself when top-level).</summary>
        public OrganizationSection TopLevel(int? sectionId)
        {
            var section = Get(sectionId);
            if (section == null)
            {
                return null;
            }

            return Get(section.ParentSectionId) ?? section;
        }

        /// <summary>Tag prefix for NEW assets in the section: its own, else its parent's; null = none.</summary>
        public string TagPrefixFor(int? sectionId)
        {
            var section = Get(sectionId);
            if (section == null)
            {
                return null;
            }

            // Allan 2026-11-16: a sub-group has no prefix of its own; it shares its parent section's.
            if (section.ParentSectionId.HasValue)
            {
                var parent = Get(section.ParentSectionId);
                return parent != null && !string.IsNullOrWhiteSpace(parent.TagPrefix) ? parent.TagPrefix.Trim() : null;
            }

            return string.IsNullOrWhiteSpace(section.TagPrefix) ? null : section.TagPrefix.Trim();
        }

        /// <summary>
        /// A query-string token: a section id ("12"), or a section code / name of THIS company (case and spaces ignored,
        /// so an old bookmark such as ?Section=Prep or ?Section=SeniorSchool still finds a section coded or named that way).
        /// Null when nothing matches.
        /// </summary>
        public int? ResolveToken(string token)
        {
            var text = (token ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                return null;
            }

            int id;
            if (int.TryParse(text, out id))
            {
                return Get(id) != null ? (int?)id : null;
            }

            var key = Squash(text);
            var match = _all.FirstOrDefault(x => Squash(x.Code) == key)
                ?? _all.FirstOrDefault(x => Squash(x.Name) == key);
            return match == null ? (int?)null : match.Id;
        }

        /// <summary>The section a unit belongs to: its own SectionId, else the nearest ancestor's (cycle-safe).</summary>
        public static int? EffectiveSectionId(Department unit, Func<int, Department> getById)
        {
            var visited = new HashSet<int>();
            var current = unit;
            var depth = 0;
            while (current != null && depth < 32 && visited.Add(current.Id))
            {
                if (current.SectionId.HasValue)
                {
                    return current.SectionId;
                }

                if (!current.ParentDepartmentId.HasValue || getById == null)
                {
                    return null;
                }

                current = getById(current.ParentDepartmentId.Value);
                depth++;
            }

            return null;
        }

        private static IEnumerable<OrganizationSection> Sort(IEnumerable<OrganizationSection> source)
        {
            return source.OrderBy(x => x.DisplayOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Id);
        }

        private static string Squash(string value)
        {
            return (value ?? string.Empty).Replace(" ", string.Empty).Replace("_", string.Empty).Replace("-", string.Empty).Trim().ToUpperInvariant();
        }
    }
}
