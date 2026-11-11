using Infra = AssetManagement.Infrastructure.Security;

namespace AssetManagement.Web.Helpers
{
    /// <summary>
    /// Web facade over the shared <see cref="Infra.EncryptionHelper"/> so existing call sites keep compiling.
    /// </summary>
    public static class EncryptionHelper
    {
        internal const string PublicDefaultKey = Infra.EncryptionHelper.PublicDefaultKey;

        internal static void SetKeysForTests(string currentKey, string previousKey)
        {
            Infra.EncryptionHelper.SetKeysForTests(currentKey, previousKey);
        }

        internal static void ClearKeysForTests()
        {
            Infra.EncryptionHelper.ClearKeysForTests();
        }

        public static string Encrypt(string clearText)
        {
            return Infra.EncryptionHelper.Encrypt(clearText);
        }

        public static string Decrypt(string cipherText)
        {
            return Infra.EncryptionHelper.Decrypt(cipherText);
        }
    }
}