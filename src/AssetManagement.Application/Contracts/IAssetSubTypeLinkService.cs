using System.Collections.Generic;
using AssetManagement.Application.ViewModels;

namespace AssetManagement.Application.Contracts
{
    /// <summary>Linked items (migration 114): sub-types of one asset type grouped as the same physical item.</summary>
    public interface IAssetSubTypeLinkService
    {
        /// <summary>False until migration 114 has been applied on this database (every read then returns empty).</summary>
        bool IsAvailable { get; }

        IList<AssetSubTypeLinkGroupVm> GetGroups();

        AssetSubTypeLinkGroupVm GetGroup(int id);

        /// <summary>The group of one sub-type, or null.</summary>
        AssetSubTypeLinkInfo GetLinkForSubType(int assetSubTypeId);

        /// <summary>Every linked sub-type of the current company: sub-type id to its group.</summary>
        IDictionary<int, AssetSubTypeLinkInfo> GetMemberMap();

        /// <summary>Active sub-types of one asset type for the picker; ones in another group carry LinkedGroupId.</summary>
        IList<AssetSubTypeLinkCandidateVm> GetCandidates(int assetTypeId, int? editingGroupId);

        int Create(AssetSubTypeLinkEditVm model);

        void Update(AssetSubTypeLinkEditVm model);

        void Delete(int id);

        /// <summary>Read-only requisition hint lines for a line's sub-type (empty when it has free stock or no links).</summary>
        IList<string> GetStockHints(int assetSubTypeId);

        /// <summary>Removes a sub-type from its group (used when the sub-type is deactivated). True when one was removed.</summary>
        bool RemoveSubType(int assetSubTypeId);
    }

    /// <summary>Whether the migration-114 tables exist (Infrastructure probes the database; tests pass a fake).</summary>
    public interface IAssetSubTypeLinkAvailability
    {
        bool IsAvailable();
    }
}
