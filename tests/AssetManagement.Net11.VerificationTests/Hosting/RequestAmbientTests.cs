using System.Threading;
using System.Threading.Tasks;
using AssetManagement.Infrastructure.Hosting;
using NUnit.Framework;

namespace AssetManagement.Net11.VerificationTests.Hosting
{
    [TestFixture]
    public class RequestAmbientTests
    {
        [Test]
        public void ItemsAndSession_Read_WithoutPush_DoNotSetHasContext()
        {
            RequestAmbient.Clear();

            var items = RequestAmbient.Items;
            var session = RequestAmbient.Session;

            Assert.IsNull(items);
            Assert.IsNull(session);
            Assert.IsFalse(RequestAmbient.HasContext);
        }

        [Test]
        public async Task Clear_PreventsStaleReads_InBackgroundContinuation()
        {
            RequestAmbient.Clear();
            var tcs = new TaskCompletionSource<bool>();

            using (RequestAmbient.Push(new RequestAmbient.AmbientState()))
            {
                RequestAmbient.Session[RequestAmbient.SessionKeyImpersonatedOrganizationId] = 42;
                Assert.IsTrue(RequestAmbient.HasContext);

                var work = Task.Run(async () =>
                {
                    await tcs.Task.ConfigureAwait(false);
                    return RequestAmbient.HasContext;
                });

                RequestAmbient.Clear();
                tcs.SetResult(true);

                var stillHasContext = await work.ConfigureAwait(false);
                Assert.IsFalse(stillHasContext);
                Assert.IsNull(RequestAmbient.Session);
            }

            Assert.IsFalse(RequestAmbient.HasContext);
        }

        [Test]
        public void DisposeScope_InvalidatesState()
        {
            RequestAmbient.Clear();
            var state = new RequestAmbient.AmbientState();
            state.Session[RequestAmbient.SessionKeyImpersonationReason] = "audit";

            using (RequestAmbient.Push(state))
            {
                Assert.IsTrue(RequestAmbient.HasContext);
            }

            Assert.IsFalse(RequestAmbient.HasContext);
            Assert.IsFalse(state.IsValid);
        }
    }
}