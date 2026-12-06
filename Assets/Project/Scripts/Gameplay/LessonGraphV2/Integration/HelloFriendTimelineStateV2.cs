using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace VRAutism.Gameplay.LessonGraphV2.Integration
{
    /// <summary>Retains this lesson's Nam/door pose when its shared director releases a timeline.</summary>
    [DisallowMultipleComponent]
    public sealed class HelloFriendTimelineStateV2 : MonoBehaviour
    {
        [SerializeField] private PlayableDirector _director;
        [SerializeField] private GameObject _nam;
        [SerializeField] private Transform[] _poseRoots;
        [SerializeField] private SignalAsset _completionSignal;
        [SerializeField] private PlayableAsset _entranceTimeline;
        [SerializeField] private PlayableAsset _departureTimeline;

        private readonly List<Pose> _poses = new List<Pose>();
        private readonly List<UnityEvent> _reactions = new List<UnityEvent>();
        private bool _captured;
        private bool _holding;

        private void OnEnable()
        {
            if (_nam != null) _nam.SetActive(false);
            if (_director == null) return;
            _director.played += OnPlayed;
            _director.stopped += OnStopped;
        }

        private void OnDisable()
        {
            if (_director != null)
            {
                _director.played -= OnPlayed;
                _director.stopped -= OnStopped;
            }
            DetachReactions();
            _holding = false;
            _poses.Clear();
        }

        private void OnPlayed(PlayableDirector director)
        {
            DetachReactions();
            // Name/age/farewell clips own only audio and lip sync. Their animator must
            // keep the standing pose captured at entrance, including between frames.
            var movesActors = director.playableAsset != null &&
                (director.playableAsset == _entranceTimeline || director.playableAsset == _departureTimeline);
            _holding = _holding && !movesActors;
            if (_nam != null) _nam.SetActive(true);
            if (_holding) return;
            _captured = false;

            // The playback controller creates and binds its receiver before calling Play.
            // Its completion continuation is asynchronous, so capture runs before Stop.
            if (_completionSignal == null) return;
            foreach (var receiver in director.GetComponents<SignalReceiver>())
            {
                var reaction = receiver.GetReaction(_completionSignal);
                if (reaction == null) continue;
                reaction.AddListener(CapturePose);
                _reactions.Add(reaction);
            }
        }

        private void CapturePose()
        {
            _poses.Clear();
            var seen = new HashSet<Transform>();
            if (_poseRoots != null)
                foreach (var root in _poseRoots)
                {
                    if (root == null) continue;
                    foreach (var item in root.GetComponentsInChildren<Transform>(true))
                        if (seen.Add(item)) _poses.Add(new Pose(item));
                }
            _captured = true;
        }

        private void OnStopped(PlayableDirector director)
        {
            // Stopped is raised before the graph is destroyed, including skip/cancellation.
            if (!_captured) CapturePose();
            _holding = true;
            DetachReactions();
            if (_nam != null && _departureTimeline != null && director.playableAsset == _departureTimeline)
                _nam.SetActive(false);
        }

        private void LateUpdate()
        {
            if (!_holding) return;
            foreach (var pose in _poses) pose.Apply();
        }

        private void DetachReactions()
        {
            foreach (var reaction in _reactions) reaction.RemoveListener(CapturePose);
            _reactions.Clear();
        }

        private readonly struct Pose
        {
            private readonly Transform _transform;
            private readonly Vector3 _position;
            private readonly Quaternion _rotation;
            private readonly Vector3 _scale;
            public Pose(Transform transform)
            {
                _transform = transform;
                _position = transform.localPosition;
                _rotation = transform.localRotation;
                _scale = transform.localScale;
            }
            public void Apply()
            {
                if (_transform == null) return;
                _transform.localPosition = _position;
                _transform.localRotation = _rotation;
                _transform.localScale = _scale;
            }
        }
    }
}
