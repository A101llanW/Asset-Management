using System.Collections.Generic;
using System.Linq;
using AssetManagement.Application.Helpers;
using AssetManagement.Domain.Entities;
using NUnit.Framework;

namespace AssetManagement.Net11.VerificationTests.Helpers
{
    [TestFixture]
    public class LabelLayoutCorruptJsonTests
    {
        [TestCase("{not json")]
        [TestCase("{\"Elements\":\"oops\"}")]
        [TestCase("[]")]
        public void Deserialize_LabelLayout_CorruptJson_FallsBackToDefault(string json)
        {
            var design = LabelLayoutDesignHelper.Deserialize(json, 76, 37);

            Assert.IsNotNull(design);
            Assert.IsNotNull(design.Elements);
            Assert.IsTrue(design.Elements.Count > 0);
            Assert.IsTrue(design.Elements.Any(x => x.Id == LabelLayoutDesignHelper.ScanCodeId));
        }

        [TestCase("{not json")]
        [TestCase("{\"Templates\":\"oops\"}")]
        [TestCase("[]")]
        public void Deserialize_LabelTemplates_CorruptJson_FallsBackToEmptyCollection(string json)
        {
            var settings = new Dictionary<string, SystemSetting>
            {
                {
                    LabelLayoutTemplateHelper.TemplatesKey,
                    new SystemSetting { SettingKey = LabelLayoutTemplateHelper.TemplatesKey, SettingValue = json }
                }
            };

            var collection = LabelLayoutTemplateHelper.Deserialize(settings);

            Assert.IsNotNull(collection);
            Assert.IsNotNull(collection.Templates);
            Assert.AreEqual(0, collection.Templates.Count);
        }
    }
}