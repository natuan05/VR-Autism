using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace VRAutism.Gameplay.LessonGraphV2
{
    // Keeps the Oculus phoneme context while polling the laughter test key through Input System.
    [RequireComponent(typeof(OVRLipSyncContext))]
    public sealed class LipSyncBlendShapes : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer skinnedMeshRenderer;
        [SerializeField] private int[] visemeToBlendTargets = Array.Empty<int>();
        [SerializeField] private int laughterBlendTarget = -1;
        [SerializeField, Range(0f, 1f)] private float laughterThreshold = 0.5f;
        [SerializeField] private float laughterMultiplier = 1.5f;
        [SerializeField, Range(1, 100)] private int smoothAmount = 70;

        private OVRLipSyncContext _context;

        private void Start()
        {
            _context = GetComponent<OVRLipSyncContext>();
            _context.Smoothing = smoothAmount;
        }

        private void Update()
        {
            if (skinnedMeshRenderer == null)
                return;

            var frame = _context.GetCurrentPhonemeFrame();
            if (frame != null)
            {
                int visemeCount = Mathf.Min(visemeToBlendTargets.Length, frame.Visemes.Length);
                for (int i = 0; i < visemeCount; i++)
                {
                    int blendTarget = visemeToBlendTargets[i];
                    if (blendTarget >= 0)
                        skinnedMeshRenderer.SetBlendShapeWeight(blendTarget, frame.Visemes[i]);
                }

                if (laughterBlendTarget >= 0)
                {
                    float laughter = Mathf.Max(0f, frame.laughterScore - laughterThreshold);
                    float weight = Mathf.Clamp01(laughter * laughterMultiplier);
                    skinnedMeshRenderer.SetBlendShapeWeight(laughterBlendTarget, weight / Mathf.Max(laughterThreshold, 0.0001f));
                }
            }

            var laughterKey = Keyboard.current?.capsLockKey;
            if (laughterKey?.wasPressedThisFrame == true)
                _context.SetLaughterBlend(1);
            if (laughterKey?.wasReleasedThisFrame == true)
                _context.SetLaughterBlend(0);

            if (_context.Smoothing != smoothAmount)
                _context.Smoothing = smoothAmount;
        }
    }
}
