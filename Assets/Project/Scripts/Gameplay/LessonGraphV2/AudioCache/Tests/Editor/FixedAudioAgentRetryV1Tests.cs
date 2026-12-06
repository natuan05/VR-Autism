using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace VRAutism.Gameplay.LessonGraphV2.AudioCache.Tests
{
    public sealed class FixedAudioAgentRetryV1Tests
    {
        [Test]
        public void ReadyAgentStartsImmediatelyWithoutWaiting()
        {
            var waits = new List<int>();
            var attempts = 0;
            var task = Retry(() => { attempts++; return true; }, () => true,
                CancellationToken.None, waits);
            Assert.IsTrue(task.IsCompleted);
            Assert.IsTrue(task.GetAwaiter().GetResult());
            Assert.AreEqual(1, attempts);
            Assert.IsEmpty(waits);
        }

        [Test]
        public void DelayedAgentCanStartOnThirdRetryWithoutDuplicateRequests()
        {
            var waits = new List<int>();
            var attempts = 0;
            var sent = 0;
            var task = Retry(() =>
            {
                if (++attempts < 4) return false;
                sent++;
                return true;
            }, () => true, CancellationToken.None, waits);
            Assert.IsTrue(task.IsCompleted);
            Assert.IsTrue(task.GetAwaiter().GetResult());
            Assert.AreEqual(4, attempts, "Initial attempt plus three retries.");
            Assert.AreEqual(1, sent);
            CollectionAssert.AreEqual(new[] { 3000, 3000, 3000 }, waits);
        }

        [Test]
        public void UnavailableAgentStopsAfterThreeRetriesAndReportsEachRetry()
        {
            var waits = new List<int>();
            var retries = new List<int>();
            var attempts = 0;
            var task = Retry(() => { attempts++; return false; }, () => true,
                CancellationToken.None, waits, retries: retries);
            Assert.IsTrue(task.IsCompleted);
            Assert.IsFalse(task.GetAwaiter().GetResult());
            Assert.AreEqual(4, attempts);
            CollectionAssert.AreEqual(new[] { 3000, 3000, 3000 }, waits);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, retries);
        }

        [Test]
        public void NodeCancellationDuringWaitPreventsAnotherAttempt()
        {
            using (var cancellation = new CancellationTokenSource())
            {
                var waits = new List<int>();
                var attempts = 0;
                var task = Retry(() => { attempts++; return false; }, () => true,
                    cancellation.Token, waits, () => cancellation.Cancel());
                Assert.IsTrue(task.IsCompleted);
                Assert.IsTrue(task.IsCanceled);
                Assert.AreEqual(1, attempts);
                CollectionAssert.AreEqual(new[] { 3000 }, waits);
            }
        }

        [Test]
        public void SupersededOwnerCannotSendAfterWaiting()
        {
            var waits = new List<int>();
            var current = true;
            var attempts = 0;
            var task = Retry(() => { attempts++; return false; }, () => current,
                CancellationToken.None, waits, () => current = false);
            Assert.IsTrue(task.IsCompleted);
            Assert.IsFalse(task.GetAwaiter().GetResult());
            Assert.AreEqual(1, attempts);
            CollectionAssert.AreEqual(new[] { 3000 }, waits);
        }

        private static Task<bool> Retry(Func<bool> trySelect, Func<bool> isCurrent,
            CancellationToken token, List<int> waits, Action onWait = null, List<int> retries = null)
        {
            var method = typeof(FixedAudioPlaybackCoordinatorV1).GetMethod("TrySelectStreamWithRetryAsync",
                BindingFlags.Static | BindingFlags.NonPublic);
            Assert.NotNull(method, "The real coordinator must own the retry policy.");
            Func<int, CancellationToken, Task> delay = (milliseconds, cancellation) =>
            {
                waits.Add(milliseconds);
                onWait?.Invoke();
                return cancellation.IsCancellationRequested
                    ? Task.FromCanceled(cancellation) : Task.CompletedTask;
            };
            Action<int> onRetry = attempt => retries?.Add(attempt);
            return (Task<bool>)method.Invoke(null, new object[] { trySelect, isCurrent, token, onRetry, delay });
        }
    }
}
