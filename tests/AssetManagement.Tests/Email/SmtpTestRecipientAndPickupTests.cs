using System;
using System.Configuration;
using System.IO;
using System.Linq;
using AssetManagement.Application.Contracts;
using AssetManagement.Application.Email;
using AssetManagement.Infrastructure.Services;
using NUnit.Framework;

namespace AssetManagement.Tests.Email
{
    [TestFixture]
    public class SmtpTestRecipientAndPickupTests
    {
        [Test]
        public void TryResolveTestRecipient_RequiresATypedValidAddress_AndNeverInventOne()
        {
            string recipient;
            string error;
            Assert.IsFalse(SmtpSettingsResolution.TryResolveTestRecipient(null, out recipient, out error));
            Assert.IsNull(recipient);
            StringAssert.Contains("Enter the address", error);

            Assert.IsFalse(SmtpSettingsResolution.TryResolveTestRecipient("   ", out recipient, out error));
            Assert.IsFalse(SmtpSettingsResolution.TryResolveTestRecipient("not-an-email", out recipient, out error));
            StringAssert.Contains("valid", error);

            Assert.IsTrue(SmtpSettingsResolution.TryResolveTestRecipient("  qa.sink@example.test ", out recipient, out error));
            Assert.AreEqual("qa.sink@example.test", recipient);
            Assert.IsNull(error);
        }

        [Test]
        public void TrySendMessage_WritesToPickupDirectory_NeverOpensARealMailbox()
        {
            var pickup = Path.Combine(Path.GetTempPath(), "CodexAsset-smtp-pickup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(pickup);
            var previous = ConfigurationManager.AppSettings["SmtpPickupDirectory"];
            try
            {
                ConfigurationManager.AppSettings.Set("SmtpPickupDirectory", pickup);
                var settings = SmtpSettings.ForPlatform(
                    "127.0.0.1",
                    9,
                    false,
                    null,
                    null,
                    "noreply@example.test",
                    "Test",
                    true);
                var service = new EmailService(new FakePlatformSettings()).ForSettings(settings);
                string error;
                Assert.IsTrue(service.TrySendMessage("qa.sink@example.test", "Pickup probe", "<p>sink only</p>", out error), error);
                var files = Directory.GetFiles(pickup, "*.eml");
                Assert.AreEqual(1, files.Length);
                var body = File.ReadAllText(files[0]);
                StringAssert.Contains("qa.sink@example.test", body);
                StringAssert.Contains("Pickup probe", body);
                StringAssert.IsMatch("(?i)sink only", body);
            }
            finally
            {
                if (previous == null)
                {
                    ConfigurationManager.AppSettings.Set("SmtpPickupDirectory", "");
                }
                else
                {
                    ConfigurationManager.AppSettings.Set("SmtpPickupDirectory", previous);
                }

                try
                {
                    Directory.Delete(pickup, true);
                }
                catch (IOException)
                {
                }
            }
        }

        private sealed class FakePlatformSettings : IPlatformSettingsService
        {
            public string GetSetting(string key, string defaultValue)
            {
                return defaultValue;
            }

            public bool TryGetSetting(string key, out string value)
            {
                value = null;
                return false;
            }

            public void SetSetting(string key, string value, string description)
            {
            }

            public string GetExternalBaseUrl()
            {
                return null;
            }
        }
    }
}