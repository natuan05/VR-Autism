using System;
using System.Collections.Generic;
using System.Reflection;
using LiveKit;
using NUnit.Framework;
using UnityEngine;
using VRAutism.Cloud.LiveKit;
using VRAutism.Gameplay.LessonGraphV2.AudioCache;

namespace VRAutism.Gameplay.LessonGraphV2.Tests.Editor
{
    public sealed class LiveKitAudioStreamLifecycleTests
    {
        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();
        private object _router;
        private Type RouterType => typeof(LiveKitService).Assembly.GetType("VRAutism.Cloud.LiveKit.LiveKitNpcAudioRouter");

        private sealed class ProbeStream : IDisposable
        {
            public Action BeforeDispose;
            public int Disposals;
            public void Dispose() { BeforeDispose?.Invoke(); Disposals++; }
        }

        [TearDown]
        public void TearDown()
        {
            if (_router != null) Call("Reset");
            foreach (var item in _objects) if (item != null) UnityEngine.Object.DestroyImmediate(item);
            _objects.Clear();
            _router = null;
        }

        [Test]
        public void BindingSameTrackAndSourceKeepsTheExistingStream()
        {
            var source = Source("teacher");
            var stream = new ProbeStream();
            var creations = 0;
            CreateRouter((track, target) => { creations++; return stream; });
            Bind(source);
            Bind(source);
            Assert.AreEqual(1, creations, "Finishing speech must not rebuild an unchanged RTC stream.");
            Assert.AreEqual(0, stream.Disposals);
        }

        [Test]
        public void ReplacingSourceStopsOldPlaybackBeforeDisposingItsStream()
        {
            var first = Source("old-teacher");
            var second = Source("new-teacher");
            var stream = new ProbeStream { BeforeDispose = () => Assert.IsNull(first.clip) };
            var creations = 0;
            CreateRouter((track, target) => ++creations == 1 ? stream : new ProbeStream());
            Bind(first);
            PutClip(first);
            Bind(second);
            Assert.AreEqual(1, stream.Disposals);
            Assert.AreEqual(2, creations);
        }

        [Test]
        public void AcquiringFixedAudioStopsRtcPlaybackBeforeDisposingItsStream()
        {
            var source = Source("teacher");
            var stream = new ProbeStream { BeforeDispose = () => Assert.IsNull(source.clip) };
            CreateRouter((track, target) => stream);
            Call("RegisterNpcAudioRoute", "teacher-npc", source);
            Bind(source);
            PutClip(source);
            var invocation = new InvocationV1
            {
                session_id = "session", run_id = "run", activation_id = "activation",
                invocation_id = "opening", npc_binding_id = "teacher-npc", kind = "opening"
            };
            using (((IFixedAudioOwnershipRouterV1)_router).AcquireLocalPlayback(invocation, 1, "teacher-npc"))
                Assert.AreEqual(1, stream.Disposals);
        }

        [Test]
        public void ResetStopsPlaybackBeforeDisposingItsStream()
        {
            var source = Source("teacher");
            var stream = new ProbeStream { BeforeDispose = () => Assert.IsNull(source.clip) };
            CreateRouter((track, target) => stream);
            Bind(source);
            PutClip(source);
            Call("Reset");
            Assert.AreEqual(1, stream.Disposals);
        }

        [Test]
        public void SuspendedTrackUnsubscribePreservesTheLocalPlaybackClip()
        {
            var source = Source("teacher");
            CreateRouter((remoteTrack, target) => new ProbeStream());
            Call("RegisterNpcAudioRoute", "teacher-npc", source);
            Bind(source);
            var invocation = new InvocationV1
            {
                session_id = "session", run_id = "run", activation_id = "activation",
                invocation_id = "cached-opening", npc_binding_id = "teacher-npc", kind = "opening"
            };
            using (((IFixedAudioOwnershipRouterV1)_router).AcquireLocalPlayback(invocation, 1, "teacher-npc"))
            {
                PutClip(source);
                var localClip = source.clip;
                // Build only the identity needed by the callback; no native RTC handle is opened.
                var track = (RemoteAudioTrack)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(RemoteAudioTrack));
                typeof(Track).GetField("_info", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(track, new LiveKit.Proto.TrackInfo { Sid = "agent-track" });
                Call("HandleTrackUnsubscribed", track, null, null);
                Assert.AreSame(localClip, source.clip, "RTC cleanup must not stop an independently playing cached clip.");
            }
        }

        private void CreateRouter(Func<RemoteAudioTrack, AudioSource, IDisposable> factory)
        {
            _router = Activator.CreateInstance(RouterType, true);
            RouterType.GetProperty("StreamFactory", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(_router, factory);
        }

        private object Call(string name, params object[] arguments) =>
            RouterType.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_router, arguments);

        private void Bind(AudioSource source) => Call("BindV2AudioTrack", null, source, "teacher-npc", "agent-track");

        private AudioSource Source(string name)
        {
            var go = new GameObject(name);
            _objects.Add(go);
            return go.AddComponent<AudioSource>();
        }

        private void PutClip(AudioSource source)
        {
            var clip = AudioClip.Create("rtc-playback-test", 128, 1, 24000, false);
            _objects.Add(clip);
            source.clip = clip;
        }
    }
}
