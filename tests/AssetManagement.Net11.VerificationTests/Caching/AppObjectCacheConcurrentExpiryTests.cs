using System;
using System.Threading;
using AssetManagement.Application.Caching;
using NUnit.Framework;

namespace AssetManagement.Net11.VerificationTests.Caching
{
    [TestFixture]
    public class AppObjectCacheConcurrentExpiryTests
    {
        [Test]
        public void ExpiredEntry_DoesNotEvict_NewerConcurrentWrite()
        {
            const string key = "verification-expiry-race";
            AppObjectCache.Remove(key);

            var gate = new ManualResetEventSlim(false);
            Exception threadError = null;

            AppObjectCache.SetAbsolute(key, "stale", DateTime.UtcNow.AddMilliseconds(-50));

            var reader = new Thread(() =>
            {
                try
                {
                    gate.Wait();
                    for (var i = 0; i < 200; i++)
                    {
                        AppObjectCache.Get<string>(key);
                    }
                }
                catch (Exception ex)
                {
                    threadError = ex;
                }
            });
            reader.Start();

            AppObjectCache.SetAbsolute(key, "fresh", DateTime.UtcNow.AddMinutes(5));
            gate.Set();
            reader.Join(TimeSpan.FromSeconds(10));

            Assert.IsNull(threadError);
            Assert.AreEqual("fresh", AppObjectCache.Get<string>(key));
            AppObjectCache.Remove(key);
        }
    }
}