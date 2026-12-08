using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.DTOs;
using AssetManagement.Application.Helpers;
using AssetManagement.Infrastructure.Persistence;
using AssetManagement.Infrastructure.Queries;

namespace AssetManagement.Infrastructure.Repositories
{
    /// <summary>
    /// 2026-12-08 asset photo column: one query per list page (several photos per asset, newest first). The asset and the document must both belong to
    /// @OrganizationId, so a company never reads another company's photos. Same image types as the scan card photo.
    /// </summary>
    public class AssetPhotoRepository : IAssetPhotoRepository
    {
        private const string SqlTemplate = @"
SELECT ph.[AssetId], ph.[Id] AS DocumentId, ph.[FilePath], ph.[ContentType], ph.[DocumentType], ph.[UploadedAt]
FROM (
    SELECT doc.[AssetId], doc.[Id], doc.[FilePath], doc.[ContentType], doc.[DocumentType], doc.[UploadedAt],
           ROW_NUMBER() OVER (PARTITION BY doc.[AssetId] ORDER BY doc.[UploadedAt] DESC, doc.[Id] DESC) AS PhotoRank
    FROM [AssetDocument] doc
    INNER JOIN [Asset] a ON a.[Id] = doc.[AssetId] AND a.[OrganizationId] = @OrganizationId
    WHERE doc.[OrganizationId] = @OrganizationId
      AND doc.[IsActive] = 1
      AND doc.[DocumentType] LIKE 'Asset photo%'
      AND doc.[ContentType] IN ('image/jpeg', 'image/pjpeg', 'image/png', 'image/gif')
      AND doc.[FilePath] IS NOT NULL
      AND doc.[AssetId] IN ({0})
) ph
WHERE ph.PhotoRank <= @MaxPhotos
ORDER BY ph.[AssetId], ph.PhotoRank";

        private readonly ISqlConnectionFactory _connectionFactory;

        public AssetPhotoRepository(ISqlConnectionFactory connectionFactory)
        {
            _connectionFactory = connectionFactory;
        }

        /// <summary>Parameterised IN list (@a0, @a1, ...): ids are never written into the SQL text.</summary>
        public static string BuildSql(int idCount)
        {
            if (idCount <= 0)
            {
                throw new ArgumentOutOfRangeException("idCount");
            }

            var names = new StringBuilder();
            for (var i = 0; i < idCount; i++)
            {
                if (i > 0)
                {
                    names.Append(", ");
                }

                names.Append("@a").Append(i);
            }

            return string.Format(SqlTemplate, names);
        }

        public IDictionary<int, IList<AssetPhotoRef>> FindPhotos(int organizationId, IList<int> assetIds, int maxPerAsset)
        {
            var result = new Dictionary<int, IList<AssetPhotoRef>>();
            var ids = AssetPhotoRules.NormalizeAssetIds(assetIds);
            if (organizationId <= 0 || ids.Count == 0 || maxPerAsset <= 0)
            {
                return result;
            }

            using (var connection = _connectionFactory.CreateConnection())
            {
                connection.Open();
                using (var command = connection.CreateCommand())
                {
                    command.CommandText = BuildSql(ids.Count);
                    SqlQueryHelper.AddParameter(command, "@OrganizationId", organizationId);
                    SqlQueryHelper.AddParameter(command, "@MaxPhotos", maxPerAsset);
                    for (var i = 0; i < ids.Count; i++)
                    {
                        SqlQueryHelper.AddParameter(command, "@a" + i, ids[i]);
                    }

                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            var photo = new AssetPhotoRef
                            {
                                AssetId = Convert.ToInt32(reader["AssetId"]),
                                DocumentId = Convert.ToInt32(reader["DocumentId"]),
                                FilePath = SqlQueryHelper.GetString(reader, "FilePath"),
                                ContentType = SqlQueryHelper.GetString(reader, "ContentType"),
                                DocumentType = SqlQueryHelper.GetString(reader, "DocumentType"),
                                UploadedAt = SqlQueryHelper.GetDateTimeNullable(reader, "UploadedAt") ?? DateTime.MinValue
                            };
                            IList<AssetPhotoRef> photos;
                            if (!result.TryGetValue(photo.AssetId, out photos))
                            {
                                photos = new List<AssetPhotoRef>();
                                result[photo.AssetId] = photos;
                            }

                            photos.Add(photo);
                        }
                    }
                }
            }

            return result;
        }
    }
}
