using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using VRAutism.Gameplay.LessonGraphV2.Data;
using VRAutism.Gameplay.LessonGraphV2.Data.NodeConfigs;
using VRAutism.Gameplay.LessonGraphV2.Questing;
using VRAutism.Gameplay.LessonGraphV2.Questing.Sources;
using VRAutism.Gameplay.LessonGraphV2.Remote;
using VRAutism.Gameplay.LessonGraphV2.Runtime;
using VRAutism.Gameplay.LessonGraphV2.Runtime.Executors;

namespace VRAutism.Gameplay.LessonGraphV2.Tests.Editor
{
    public sealed class ButtonQuestSourceV2Tests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();
        private readonly List<CancellationTokenSource> _cancellations = new List<CancellationTokenSource>();
        private LessonGraphRunner _runner;
        private XRUIInputModule _module;
        private EventSystem _events;
        private Button _button;
        private CanvasGroup _view;
        private ButtonQuestSourceV2 _source;

        [SetUp]
        public void SetUp()
        {
            var eventHost = Host("events");
            _events = eventHost.AddComponent<EventSystem>();
            _module = eventHost.AddComponent<XRUIInputModule>();
            _runner = Host("runner").AddComponent<LessonGraphRunner>();
            var host = Host("button", typeof(RectTransform));
            _view = host.AddComponent<CanvasGroup>();
            _button = host.AddComponent<Button>();
            _source = host.AddComponent<ButtonQuestSourceV2>();
            Set(_source, "_bindingId", "manual", typeof(QuestSourceV2));
            Set(_source, "_button", _button);
            Set(_source, "_view", _view);
            Set(_source, "_runner", _runner);
            Set(_source, "_inputModule", _module);
            typeof(ButtonQuestSourceV2).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(_source, null);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var cancellation in _cancellations) { cancellation.Cancel(); cancellation.Dispose(); }
            foreach (var host in _objects) if (host != null) UnityEngine.Object.DestroyImmediate(host);
            _objects.Clear(); _cancellations.Clear();
        }

        [UnityTest] public IEnumerator ButtonFirst_ReportsButtonAndCancelsVoice() => Winner(buttonWins: true);
        [UnityTest] public IEnumerator VoiceFirst_ReportsVoiceAndCancelsButton() => Winner(buttonWins: false);

        private IEnumerator Winner(bool buttonWins)
        {
            var voice = Host("voice").AddComponent<VoiceStandIn>();
            Set(voice, "_bindingId", "voice", typeof(QuestSourceV2));
            typeof(QuestSourceV2).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(voice, null);
            QuestSourceResult loser = null;
            (buttonWins ? (QuestSourceV2)voice : _source).Terminated += result => loser = result;
            var cancellation = new CancellationTokenSource(); _cancellations.Add(cancellation);
            var context = new NodeExecutionContext("run", "a", "graph",
                new LessonNodeData("quest", NodeType.Quest, new QuestNodeConfig(new List<string> { "voice", "manual" }, -1f)),
                0d, cancellation.Token, default, default, null, null);
            var task = new QuestNodeExecutor(new Resolver(voice, _source)).ExecuteAsync(context);
            Publish("a");
            var pointer = Pointer(7);
            Raise("pointerDown", pointer);
            if (buttonWins) Click(pointer); else voice.Complete("a");
            // Replayed onClick and the competing old pointer cannot settle another result.
            _button.onClick.Invoke();
            for (var frame = 0; frame < 60 && !task.IsCompleted; frame++) yield return null;
            Assert.IsTrue(task.IsCompleted, "Quest did not settle in 60 editor frames.");
            var result = task.GetAwaiter().GetResult();
            Assert.AreEqual(NodeStatus.Success, result.Status);
            Assert.AreEqual(buttonWins ? "button" : "voice", result.CompletionChannel);
            Assert.AreEqual(QuestSourceTerminalStatus.Cancelled, loser.Status);
            Assert.AreEqual(0f, _view.alpha);
            Assert.IsTrue(_source.IsAvailable);
        }

        [Test]
        public void Gesture_RequiresReadyScopeSamePointerAndFreshPressAfterPause()
        {
            var pointer = Pointer(7);
            Raise("pointerDown", pointer); Click(pointer);
            Assert.AreEqual(QuestSourceState.Inactive, _source.State);
            Activate("a");
            Publish("a", ready: false);
            Raise("pointerDown", pointer); Click(pointer);
            Assert.AreEqual(QuestSourceState.Active, _source.State);
            Publish("a");
            Raise("pointerDown", pointer); Click(Pointer(8));
            Assert.AreEqual(QuestSourceState.Active, _source.State);
            Raise("pointerDown", pointer);
            Publish("a", status: "pausing");
            Publish("a");
            Click(pointer);
            Assert.AreEqual(QuestSourceState.Active, _source.State);
            Raise("pointerDown", pointer); Click(pointer);
            Assert.AreEqual(QuestSourceState.Completed, _source.State);
        }

        [Test]
        public void CleanupAndReactivation_RejectOldGestureAndOwnedCallback()
        {
            Activate("old"); Publish("old");
            var pointer = Pointer(7);
            Raise("pointerDown", pointer);
            var oldClick = (UnityAction)typeof(ButtonQuestSourceV2).GetField("_clickListener", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_source);
            _source.TryCancel(new QuestSourceCancellation("old", "pause"));
            Assert.AreEqual(0f, _view.alpha);
            Assert.IsTrue(_source.gameObject.activeSelf);
            Assert.IsTrue(_source.TryRearmAfterPause("old"));
            Activate("new"); Publish("new");
            Click(pointer); oldClick();
            Assert.AreEqual(QuestSourceState.Active, _source.State);
            var count = 0;
            _source.Terminated += result => count++;
            Raise("pointerDown", pointer); Click(pointer); _button.onClick.Invoke();
            Assert.AreEqual(1, count);
            Assert.IsNull(typeof(UIInputModule).GetField("pointerDown", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_module));
        }

        private void Activate(string id) => Assert.IsTrue(_source.TryActivate(new QuestSourceActivation(id, DateTimeOffset.UtcNow, 0d, "run")));
        private void Publish(string id, string status = "running", bool ready = true)
        {
            var state = new LessonStateV2 { run_id = "run", activation_id = id, status = status,
                bindings = ready ? new[] { new LessonBindingV2 { binding_id = "manual" } } : Array.Empty<LessonBindingV2>() };
            Set(_runner, "_currentState", state);
            var callbacks = (Action<LessonStateV2>)typeof(LessonGraphRunner).GetField("StateChanged", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_runner);
            callbacks?.Invoke(state);
        }
        private PointerEventData Pointer(int id) => new PointerEventData(_events) { pointerId = id, button = PointerEventData.InputButton.Left, eligibleForClick = true };
        private void Click(PointerEventData pointer) { Raise("pointerClick", pointer); _button.onClick.Invoke(); }
        private void Raise(string name, PointerEventData pointer)
        {
            var callbacks = (Action<GameObject, PointerEventData>)typeof(UIInputModule).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(_module);
            callbacks?.Invoke(_button.gameObject, pointer);
        }
        private GameObject Host(string name, params Type[] components) { var host = new GameObject(name, components); _objects.Add(host); return host; }
        private static void Set(object target, string name, object value, Type type = null) =>
            (type ?? target.GetType()).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
        private sealed class Resolver : IQuestBindingResolver
        {
            private readonly QuestSourceV2[] _sources;
            public Resolver(params QuestSourceV2[] sources) { _sources = sources; }
            public QuestBindingResolution Resolve(string id) => QuestBindingResolution.Success(Array.Find(_sources, source => source.BindingId == id));
        }
        private sealed class VoiceStandIn : QuestSourceV2 { public void Complete(string id) => TryComplete(id, "voice"); }
    }
}
