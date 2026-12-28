using System.Collections.Generic;

namespace AssetManagement.Application.Models.Assistant
{
    public sealed class AssistantPageResult<T>
    {
        public IList<T> Items { get; set; }

        public int TotalCount { get; set; }

        public int Page { get; set; }

        public int PageSize { get; set; }

        public bool HasMore { get; set; }
    }
}