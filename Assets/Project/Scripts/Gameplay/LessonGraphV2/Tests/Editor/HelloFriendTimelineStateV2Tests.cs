#if UNITY_EDITOR
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using VRAutism.Gameplay.LessonGraphV2.Integration;

public sealed class HelloFriendTimelineStateV2Tests
{
    [Test]
    public void DynamicCompletionReactionPreservesPoseAfterDirectorCleanup()
    {
        var host = new GameObject("timeline");
        var nam = new GameObject("Nam");
        var bone = new GameObject("bone");
        bone.transform.SetParent(nam.transform);
        var signal = ScriptableObject.CreateInstance<SignalAsset>();
        try
        {
            var director = host.AddComponent<PlayableDirector>();
            var state = host.AddComponent<HelloFriendTimelineStateV2>();
            Set(state, "_director", director);
            Set(state, "_nam", nam);
            Set(state, "_completionSignal", signal);
            Set(state, "_poseRoots", new[] { nam.transform });
            Call(state, "OnDisable");
            Call(state, "OnEnable");
            Assert.That(nam.activeSelf, Is.False);
            var receiver = host.AddComponent<SignalReceiver>();
            receiver.AddReaction(signal, new UnityEvent());
            Call(state, "OnPlayed", director);
            bone.transform.localPosition = new Vector3(1, 2, 3);
            receiver.GetReaction(signal).Invoke();
            bone.transform.localPosition = Vector3.zero;
            Call(state, "OnStopped", director);
            Call(state, "LateUpdate");
            Assert.That(bone.transform.localPosition, Is.EqualTo(new Vector3(1, 2, 3)));
            Assert.That(nam.activeSelf, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(nam);
            Object.DestroyImmediate(signal);
        }
    }

    [Test]
    public void AudioOnlyTimelineRetainsStandingPoseWhileAnimatorUpdates()
    {
        var host = new GameObject("timeline");
        var nam = new GameObject("Nam");
        var signal = ScriptableObject.CreateInstance<SignalAsset>();
        var audio = ScriptableObject.CreateInstance<TimelineAsset>();
        try
        {
            var director = host.AddComponent<PlayableDirector>();
            var state = host.AddComponent<HelloFriendTimelineStateV2>();
            Set(state, "_director", director);
            Set(state, "_nam", nam);
            Set(state, "_completionSignal", signal);
            Set(state, "_poseRoots", new[] { nam.transform });
            Call(state, "OnDisable");
            Call(state, "OnEnable");
            var receiver = host.AddComponent<SignalReceiver>();
            receiver.AddReaction(signal, new UnityEvent());
            Call(state, "OnPlayed", director);
            nam.transform.localPosition = new Vector3(0, 0, 4);
            receiver.GetReaction(signal).Invoke();
            Call(state, "OnStopped", director);
            director.playableAsset = audio;
            Call(state, "OnPlayed", director);
            nam.transform.localPosition = Vector3.zero;
            Call(state, "LateUpdate");
            Assert.That(nam.transform.localPosition, Is.EqualTo(new Vector3(0, 0, 4)));
            receiver.GetReaction(signal).Invoke();
            Call(state, "OnStopped", director);
            nam.transform.localPosition = Vector3.zero;
            Call(state, "LateUpdate");
            Assert.That(nam.transform.localPosition, Is.EqualTo(new Vector3(0, 0, 4)));
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(nam);
            Object.DestroyImmediate(signal);
            Object.DestroyImmediate(audio);
        }
    }

    [Test]
    public void DepartureStopHidesNamAndReleasesSignalListener()
    {
        var host = new GameObject("timeline");
        var nam = new GameObject("Nam");
        var signal = ScriptableObject.CreateInstance<SignalAsset>();
        var leave = ScriptableObject.CreateInstance<TimelineAsset>();
        try
        {
            var director = host.AddComponent<PlayableDirector>();
            director.playableAsset = leave;
            var state = host.AddComponent<HelloFriendTimelineStateV2>();
            Set(state, "_director", director);
            Set(state, "_nam", nam);
            Set(state, "_completionSignal", signal);
            Set(state, "_departureTimeline", leave);
            Set(state, "_poseRoots", new[] { nam.transform });
            Call(state, "OnDisable");
            Call(state, "OnEnable");
            var receiver = host.AddComponent<SignalReceiver>();
            receiver.AddReaction(signal, new UnityEvent());
            Call(state, "OnPlayed", director);
            Call(state, "OnStopped", director);
            Assert.That(nam.activeSelf, Is.False);
            nam.transform.localPosition = Vector3.one;
            receiver.GetReaction(signal).Invoke();
            nam.transform.localPosition = Vector3.zero;
            Call(state, "LateUpdate");
            Assert.That(nam.transform.localPosition, Is.EqualTo(Vector3.zero));
        }
        finally
        {
            Object.DestroyImmediate(host);
            Object.DestroyImmediate(nam);
            Object.DestroyImmediate(signal);
            Object.DestroyImmediate(leave);
        }
    }

    private static void Set(object value, string name, object field) =>
        value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(value, field);
    private static void Call(object value, string name, params object[] args) =>
        value.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(value, args);
}
#endif
