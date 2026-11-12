using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;
using VRAutism.Gameplay.LessonGraphV2.Remote;
using VRAutism.Gameplay.LessonGraphV2.Runtime;

namespace VRAutism.Gameplay.LessonGraphV2.Questing.Sources
{
    /// <summary>A controller click alternative, scoped to one running Quest activation.</summary>
    [DisallowMultipleComponent]
    public sealed class ButtonQuestSourceV2 : QuestSourceV2
    {
        [SerializeField] private Button _button;
        [Tooltip("Hide graphics/raycasts with this group; keep the source host enabled.")]
        [SerializeField] private CanvasGroup _view;
        [SerializeField] private LessonGraphRunner _runner;
        [Tooltip("Reuse the scene rig's existing XR UI module and EventSystem.")]
        [SerializeField] private XRUIInputModule _inputModule;

        private UnityAction _clickListener;
        private string _runId;
        private string _pressedActivation;
        private PointerEventData _pressedPointer;
        private int _pointerId;
        private int _clickFrame = -1;
        private bool _clickPermitted;

        protected override void Awake()
        {
            base.Awake();
            Show(false);
        }

        protected override void OnSourceActivated(QuestSourceActivation activation)
        {
            ClearGesture();
            _runId = activation.RunId;
            if (_button == null || _view == null || _runner == null || _inputModule == null ||
                _view.transform != _button.transform && !_button.transform.IsChildOf(_view.transform))
            {
                TryFail(activation.ActivationId, QuestSourceFailureCodes.BindingUnavailable);
                return;
            }

            // The module announces the actual pointer click BEFORE Button.OnPointerClick.
            // Using these events avoids depending on component callback ordering, and means
            // a direct/queued onClick cannot manufacture a fresh pointer gesture.
            _inputModule.pointerDown += HandlePointerDown;
            _inputModule.pointerClick += HandlePointerClick;
            _runner.StateChanged += HandleRunnerState;
            StateChanged += HandleSourceState;
            var activationId = activation.ActivationId;
            _clickListener = () => CompleteClick(activationId);
            _button.onClick.AddListener(_clickListener);
            RefreshView();
        }

        protected override void OnSourceCleanup()
        {
            if (_inputModule != null)
            {
                _inputModule.pointerDown -= HandlePointerDown;
                _inputModule.pointerClick -= HandlePointerClick;
            }
            if (_runner != null) _runner.StateChanged -= HandleRunnerState;
            StateChanged -= HandleSourceState;
            if (_button != null && _clickListener != null) _button.onClick.RemoveListener(_clickListener);
            _clickListener = null;
            _runId = null;
            ClearGesture();
            Show(false);
        }

        private bool CanInteract(string activationId)
        {
            if (State != QuestSourceState.Active || activationId != CurrentActivationId ||
                _runner == null || !_runner.isActiveAndEnabled || _inputModule == null || !_inputModule.isActiveAndEnabled)
                return false;
            var state = _runner.CurrentState;
            if (state == null || state.status != "running" || state.run_id != _runId ||
                state.activation_id != activationId || state.bindings == null)
                return false;
            // BeginActivation announces running before ExecuteAsync activates the sources.
            // Only SetExecutorReady publishes the eligible binding list for this scope.
            foreach (var binding in state.bindings)
                if (binding != null && string.Equals(binding.binding_id, BindingId, StringComparison.Ordinal)) return true;
            return false;
        }

        private void HandlePointerDown(GameObject target, PointerEventData pointer)
        {
            if (pointer == null || pointer.button != PointerEventData.InputButton.Left ||
                ExecuteEvents.GetEventHandler<IPointerClickHandler>(target) != _button.gameObject)
                return;
            ClearGesture();
            if (!CanInteract(CurrentActivationId) || !_button.IsInteractable()) return;
            _pressedActivation = CurrentActivationId;
            _pressedPointer = pointer;
            _pointerId = pointer.pointerId;
        }

        private void HandlePointerClick(GameObject target, PointerEventData pointer)
        {
            _clickPermitted = false;
            if (target != _button.gameObject || pointer == null || !ReferenceEquals(pointer, _pressedPointer) ||
                pointer.pointerId != _pointerId || pointer.button != PointerEventData.InputButton.Left ||
                !pointer.eligibleForClick || !CanInteract(_pressedActivation) || !_button.IsInteractable())
                return;
            _clickPermitted = true;
            _clickFrame = Time.frameCount;
        }

        private void CompleteClick(string activationId)
        {
            if (!_clickPermitted || _clickFrame != Time.frameCount || activationId != _pressedActivation ||
                !CanInteract(activationId)) return;
            ClearGesture();
            Show(false);
            TryComplete(activationId, "button");
        }

        private void HandleRunnerState(LessonStateV2 state) => RefreshView();
        private void HandleSourceState(QuestSourceState state) => RefreshView();

        private void RefreshView()
        {
            bool visible = CanInteract(CurrentActivationId);
            if (!visible) ClearGesture();
            Show(visible);
        }

        private void Show(bool visible)
        {
            if (_view != null)
            {
                _view.alpha = visible ? 1f : 0f;
                _view.interactable = visible;
                _view.blocksRaycasts = visible;
            }
            if (_button != null) _button.interactable = visible;
        }

        private void ClearGesture()
        {
            _pressedActivation = null;
            _pressedPointer = null;
            _pointerId = int.MinValue;
            _clickFrame = -1;
            _clickPermitted = false;
        }
    }
}
