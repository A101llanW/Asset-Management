using System.Linq;
using AssetManagement.Application.Services.Assistant.Security;
using AssetManagement.Domain.Entities;
using AssetManagement.Tests.Helpers;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.Security
{
    [TestFixture]
    public class AssistantAuditLogWriterTests
    {
        [Test]
        public void T35_AppendOnly_InsertsRow()
        {
            var uow = new FakeUnitOfWork();
            var writer = new AssistantAuditLogWriter(uow);
            writer.Append(new AssistantAuditLogEntry
            {
                OrganizationId = 1,
                ActorUserId = "user-1",
                CorrelationId = "c1",
                ToolName = "asset_get",
                Decision = "Blocked",
                ArgumentSummary = "test"
            });

            Assert.AreEqual(1, uow.Repository<AssistantAuditLog>().GetAll().Count());
        }

        [Test]
        public void T35_Type_HasNoUpdateOrDeleteMethods()
        {
            var methods = typeof(IAssistantAuditLogWriter).GetMethods();
            Assert.AreEqual(1, methods.Length);
            Assert.AreEqual("Append", methods[0].Name);
        }
    }
}