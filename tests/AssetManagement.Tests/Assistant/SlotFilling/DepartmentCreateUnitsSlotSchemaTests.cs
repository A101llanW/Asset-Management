using AssetManagement.Application.Contracts.Assistant;
using NUnit.Framework;

namespace AssetManagement.Tests.Assistant.SlotFilling
{
    [TestFixture]
    public class DepartmentCreateUnitsSlotSchemaTests
    {
        [Test]
        public void Schema_RegistersDepartmentCreateUnits()
        {
            var registry = new AssetManagement.Application.Services.Assistant.SlotFilling.ToolSlotSchemaRegistry();
            var schema = registry.Get(AssistantSlotToolNames.DepartmentCreateUnits);
            Assert.IsNotNull(schema);
            Assert.AreEqual("Departments.Create", schema.RequiredPermission);
            Assert.AreEqual(10, schema.MaxItems);
        }
    }
}