using AssetManagement.Application.Contracts;
using AssetManagement.Application.Security;
using NUnit.Framework;

namespace AssetManagement.Tests.Security
{
    [TestFixture]
    public class DeploymentSecuritySettingsTests
    {
        [Test]
        public void RequireMfaForAllUsers_DefaultsToFalseWhenUnset()
        {
            Assert.IsFalse(DeploymentSecuritySettings.RequireMfaForAllUsers);
        }

        [Test]
        public void RequireHttpsRedirect_DefaultsToFalseWhenUnset()
        {
            Assert.IsFalse(DeploymentSecuritySettings.RequireHttpsRedirect);
        }

        [Test]
        public void MfaAllowAnyCode_DefaultsToFalseWhenUnset()
        {
            Assert.IsFalse(DeploymentSecuritySettings.MfaAllowAnyCode);
        }

        [Test]
        public void RequiresSmtpForAuthEmails_IsInverseOfMfaAllowAnyCode()
        {
            Assert.AreEqual(!DeploymentSecuritySettings.MfaAllowAnyCode, DeploymentSecuritySettings.RequiresSmtpForAuthEmails);
        }

        [Test]
        public void ShowDemoBanner_DefaultsWithMfaAllowAnyCode_WhenUnset()
        {
            // AppSettings unset in unit-test host => both fall back to false.
            Assert.AreEqual(DeploymentSecuritySettings.MfaAllowAnyCode, DeploymentSecuritySettings.ShowDemoSecurityBanner);
            Assert.AreEqual(DeploymentSecuritySettings.ShowDemoSecurityBanner, DeploymentSecuritySettings.ShowDemoBanner);
        }

        [Test]
        public void IsSecurityRelaxed_False_WhenDefaultsUnset()
        {
            Assert.IsFalse(DeploymentSecuritySettings.IsSecurityRelaxed);
        }
    }

    [TestFixture]
    public class EmailConfigurationStatusTests
    {
        [Test]
        public void IsReadyForAuthDelivery_RequiresHostAndFromEmail()
        {
            var status = new EmailConfigurationStatus
            {
                HasSmtpHost = true,
                HasFromEmail = true,
                RequiresDelivery = true
            };

            Assert.IsTrue(status.IsReadyForAuthDelivery);
            Assert.IsFalse(status.IsBlockingProductionAuth);
            Assert.AreEqual(0, status.GetMissingRequirements().Length);
        }

        [Test]
        public void IsBlockingProductionAuth_WhenDeliveryRequiredAndHostMissing()
        {
            var status = new EmailConfigurationStatus
            {
                HasSmtpHost = false,
                HasFromEmail = false,
                RequiresDelivery = true
            };

            Assert.IsFalse(status.IsReadyForAuthDelivery);
            Assert.IsTrue(status.IsBlockingProductionAuth);
            CollectionAssert.Contains(status.GetMissingRequirements(), "SmtpHost");
            CollectionAssert.Contains(status.GetMissingRequirements(), "FromEmail");
        }
    }

    [TestFixture]
    public class SmtpStartupValidatorTests
    {
        private sealed class StubEmailService : IEmailService
        {
            private readonly EmailConfigurationStatus _status;

            public StubEmailService(EmailConfigurationStatus status)
            {
                _status = status;
            }

            public bool IsConfigured
            {
                get { return _status.IsReadyForAuthDelivery; }
            }

            public bool UsesOrganizationSmtp
            {
                get { return false; }
            }

            public string RouteDescription
            {
                get { return "stub"; }
            }

            public EmailConfigurationStatus GetConfigurationStatus()
            {
                return _status;
            }

            public IEmailService ForOrganization(int? organizationId)
            {
                return this;
            }

            public IEmailService ForSettings(AssetManagement.Application.Email.SmtpSettings settings)
            {
                return this;
            }

            public void SendPasswordResetEmail(string to, string resetLink)
            {
            }

            public void SendUserInvitationEmail(string to, string inviteLink, string organizationName)
            {
            }

            public void SendMfaCodeEmail(string to, string code)
            {
            }

            public bool SendTestEmail(string to, out string errorMessage)
            {
                errorMessage = null;
                return true;
            }

            public bool TrySendSecurityAlert(string to, string subject, string body)
            {
                return false;
            }

            public bool TrySendMessage(string to, string subject, string htmlBody, out string errorMessage)
            {
                errorMessage = null;
                return true;
            }

        }

        [Test]
        public void ValidateForStartup_ReturnsNullWhenSmtpConfigured()
        {
            var emailService = new StubEmailService(new EmailConfigurationStatus
            {
                HasSmtpHost = true,
                HasFromEmail = true,
                RequiresDelivery = true
            });

            Assert.IsNull(SmtpStartupValidator.ValidateForStartup(emailService));
        }

        [Test]
        public void ValidateForStartup_ReturnsMessageWhenSmtpMissingInProductionMode()
        {
            var emailService = new StubEmailService(new EmailConfigurationStatus
            {
                HasSmtpHost = false,
                HasFromEmail = false,
                RequiresDelivery = true
            });

            var message = SmtpStartupValidator.ValidateForStartup(emailService);
            Assert.IsNotNull(message);
            StringAssert.Contains("SmtpHost", message);
        }
    }
}
