using System;
using System.Threading.Tasks;
using LiveKit;
using LiveKit.Proto;
using UnityEngine;

namespace VRAutism.Cloud.LiveKit
{
    internal interface ILiveKitMicrophonePublication : IDisposable
    {
        Task PublishAsync(RoomConnectionHandle handle);
        void Start();
        void SetMuted(bool muted);
        void Unpublish(RoomConnectionHandle handle);
    }

    internal interface ILiveKitMicrophonePublicationFactory
    {
        bool TryCreate(Transform parent, out ILiveKitMicrophonePublication publication);
    }

    internal sealed class LiveKitMicrophonePublisher
    {
        private readonly ILiveKitMicrophonePublicationFactory _factory;
        private readonly Transform _parent;
        private ILiveKitMicrophonePublication _activePublication;
        private RoomConnectionHandle _activeHandle;
        private PendingPublication _pendingPublication;
        private bool _enabledDesired;

        internal LiveKitMicrophonePublisher(
            ILiveKitMicrophonePublicationFactory factory,
            Transform parent)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
            _parent = parent;
        }

        internal async Task SetEnabledAsync(
            bool enable,
            RoomConnectionHandle handle,
            Func<long, bool> isGenerationCurrent)
        {
            if (!enable)
            {
                _enabledDesired = false;
                if (_activePublication != null)
                    _activePublication.SetMuted(true);
                return;
            }

            _enabledDesired = true;

            if (_activePublication != null)
            {
                _activePublication.SetMuted(false);
                return;
            }

            if (_pendingPublication != null)
                return;

            if (handle == null || !handle.IsConnected)
                return;

            if (!_factory.TryCreate(_parent, out var candidate) || candidate == null)
                return;

            var capturedHandle = handle;
            var pending = new PendingPublication(candidate, capturedHandle);
            _pendingPublication = pending;
            try
            {
                await candidate.PublishAsync(capturedHandle);

                if (!ReferenceEquals(_pendingPublication, pending) || pending.Cleaned)
                    return;

                if (!_enabledDesired)
                {
                    Cleanup(pending);
                    _pendingPublication = null;
                    return;
                }

                if (isGenerationCurrent == null || !isGenerationCurrent(capturedHandle.Generation))
                {
                    Cleanup(pending);
                    _pendingPublication = null;
                    return;
                }

                candidate.Start();
                candidate.SetMuted(false);
                _activePublication = candidate;
                _activeHandle = capturedHandle;
                _pendingPublication = null;
            }
            catch (Exception exception)
            {
                if (pending.Cleaned || !ReferenceEquals(_pendingPublication, pending))
                    return;

                Cleanup(pending);
                _pendingPublication = null;
                Debug.LogError($"[LiveKitService] ❌ Lỗi xử lý Mic: {exception.Message}");
            }
        }

        internal void Stop()
        {
            var publication = _activePublication;
            var handle = _activeHandle;
            _activePublication = null;
            _activeHandle = null;

            var pending = _pendingPublication;
            _pendingPublication = null;

            if (pending != null)
                Cleanup(pending);

            if (publication == null)
                return;

            Rollback(publication, handle);
        }

        private sealed class PendingPublication
        {
            internal readonly ILiveKitMicrophonePublication Publication;
            internal readonly RoomConnectionHandle Handle;
            internal bool Cleaned;

            internal PendingPublication(
                ILiveKitMicrophonePublication publication,
                RoomConnectionHandle handle)
            {
                Publication = publication;
                Handle = handle;
            }
        }

        private static void Cleanup(PendingPublication pending)
        {
            if (pending.Cleaned)
                return;

            pending.Cleaned = true;
            Rollback(pending.Publication, pending.Handle);
        }

        private static void Rollback(
            ILiveKitMicrophonePublication publication,
            RoomConnectionHandle handle)
        {
            try
            {
                publication.Unpublish(handle);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Microphone unpublish cleanup notice: {exception.Message}");
            }

            try
            {
                publication.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Microphone dispose cleanup notice: {exception.Message}");
            }
        }
    }

    internal sealed class LiveKitMicrophonePublicationFactory : ILiveKitMicrophonePublicationFactory
    {
        public bool TryCreate(Transform parent, out ILiveKitMicrophonePublication publication)
        {
            publication = null;
            if (Microphone.devices == null || Microphone.devices.Length == 0)
            {
                Debug.LogError("[LiveKitService] ❌ Không tìm thấy thiết bị Microphone nào trên máy!");
                return false;
            }

            var microphoneDevice = Microphone.devices[0];
            Debug.Log($"[LiveKitService] 🎙️ Tìm thấy Mic phần cứng: '{microphoneDevice}'. Đang khởi tạo luồng...");

            GameObject micGameObject = null;
            try
            {
                micGameObject = new GameObject($"LiveKitMic_{microphoneDevice}");
                micGameObject.transform.SetParent(parent);
                var sampleRate = BufferedMicrophoneRtcSource.ResolveSampleRate(microphoneDevice);
                var micSource = new BufferedMicrophoneRtcSource(microphoneDevice, micGameObject, sampleRate);
                publication = new LiveKitMicrophonePublication(micGameObject, micSource);
                return true;
            }
            catch (Exception exception)
            {
                if (micGameObject != null)
                    UnityEngine.Object.Destroy(micGameObject);

                Debug.LogError($"[LiveKitService] ❌ Lỗi khởi tạo Mic: {exception.Message}");
                return false;
            }
        }
    }

    internal sealed class LiveKitMicrophonePublication : ILiveKitMicrophonePublication
    {
        private readonly GameObject _micGameObject;
        private readonly BufferedMicrophoneRtcSource _micSource;
        private LocalAudioTrack _localAudioTrack;
        private bool _disposed;

        internal LiveKitMicrophonePublication(GameObject micGameObject, BufferedMicrophoneRtcSource micSource)
        {
            _micGameObject = micGameObject ?? throw new ArgumentNullException(nameof(micGameObject));
            _micSource = micSource ?? throw new ArgumentNullException(nameof(micSource));
        }

        public async Task PublishAsync(RoomConnectionHandle handle)
        {
            _localAudioTrack = LocalAudioTrack.CreateAudioTrack("microphone", _micSource, handle.SdkRoom);
            var options = new TrackPublishOptions
            {
                AudioEncoding = new AudioEncoding { MaxBitrate = 64000 },
                Source = TrackSource.SourceMicrophone,
                Dtx = false,
                Red = true
            };

            await handle.Adapter.PublishAudioTrackAsync(_localAudioTrack, options);
            Debug.Log("[LiveKitService] 🎙️ Đã Publish luồng Microphone lên LiveKit Server thành công!");
        }

        public void Start()
        {
            _micSource.Start();
        }

        public void SetMuted(bool muted)
        {
            if (_localAudioTrack != null)
                ((ILocalTrack)_localAudioTrack).SetMute(muted);

            Debug.Log(muted
                ? "[LiveKitService] 🎙️ MICROPHONE ĐÃ TẮT & MUTE"
                : "[LiveKitService] 🎙️ MICROPHONE ĐANG BẬT & UNMUTE (Đang thu âm)");
        }

        public void Unpublish(RoomConnectionHandle handle)
        {
            if (_localAudioTrack != null && handle != null)
                handle.Adapter.UnpublishAudioTrack(_localAudioTrack);
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            try
            {
                _micSource.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Microphone source dispose cleanup notice: {exception.Message}");
            }

            if (_micGameObject != null)
            {
                try
                {
                    UnityEngine.Object.Destroy(_micGameObject);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[LiveKitService] Microphone object cleanup notice: {exception.Message}");
                }
            }

            _localAudioTrack = null;
        }
    }

    /// <summary>
    /// Reads PCM frames directly from Unity's Microphone ring buffer via GetPosition/GetData
    /// using a 10-second looping AudioClip and 20ms frame chunks, avoiding the 1-second
    /// AudioSource playback clock drift & wraparound clicks present in LiveKit's MicrophoneSource.
    /// </summary>
    internal sealed class BufferedMicrophoneRtcSource : RtcAudioSource
    {
        private const int RingBufferSeconds = 10;
        private readonly string _deviceName;
        private readonly GameObject _hostObject;
        private readonly int _sampleRate;
        private BufferedMicrophonePump _pump;
        private bool _started;
        private bool _disposed;

        public override event Action<float[], int, int> AudioRead;

        internal static int ResolveSampleRate(string deviceName)
        {
            int preferred = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            try
            {
                Microphone.GetDeviceCaps(deviceName, out int minFreq, out int maxFreq);
                if (maxFreq > 0)
                {
                    int minValid = minFreq > 0 ? minFreq : 16000;
                    preferred = Mathf.Clamp(preferred, minValid, maxFreq);
                }
            }
            catch
            {
                // Keep default preferred sample rate if device caps cannot be queried
            }

            return preferred;
        }

        internal BufferedMicrophoneRtcSource(string deviceName, GameObject hostObject, int sampleRate)
            : base(RtcAudioSourceType.AudioSourceMicrophone, (uint)sampleRate, 1)
        {
            _deviceName = deviceName;
            _hostObject = hostObject ?? throw new ArgumentNullException(nameof(hostObject));
            _sampleRate = sampleRate;
        }

        public override void Start()
        {
            base.Start();
            if (_started || _hostObject == null)
                return;

            if (!Application.HasUserAuthorization(UserAuthorization.Microphone))
            {
                Debug.LogWarning("[LiveKitService] Microphone permission not granted; cannot start buffered capture.");
                return;
            }

            _pump = _hostObject.AddComponent<BufferedMicrophonePump>();
            _pump.Begin(_deviceName, _sampleRate, RingBufferSeconds, HandleFrame);
            _started = true;
        }

        private void HandleFrame(float[] monoFrame, int channels, int sampleRate)
        {
            AudioRead?.Invoke(monoFrame, channels, sampleRate);
        }

        public override void Stop()
        {
            base.Stop();
            if (!_started)
                return;

            if (_pump != null)
            {
                _pump.End();
                UnityEngine.Object.Destroy(_pump);
                _pump = null;
            }
            _started = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
                Stop();
            _disposed = true;
            base.Dispose(disposing);
        }
    }

    internal sealed class BufferedMicrophonePump : MonoBehaviour
    {
        private string _deviceName;
        private AudioClip _clip;
        private int _sampleRate;
        private int _clipChannels;
        private int _frameSamples;
        private int _lastSamplePos;
        private float[] _readBuffer;
        private float[] _monoBuffer;
        private Action<float[], int, int> _onFrame;
        private bool _running;

        internal void Begin(
            string deviceName,
            int requestedSampleRate,
            int lengthSec,
            Action<float[], int, int> onFrame)
        {
            _deviceName = deviceName;
            _onFrame = onFrame;

            try
            {
                _clip = Microphone.Start(_deviceName, loop: true, lengthSec: lengthSec, frequency: requestedSampleRate);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[LiveKitService] ❌ Microphone.Start failed: {exception.Message}");
                return;
            }

            if (_clip == null)
            {
                Debug.LogError("[LiveKitService] ❌ Microphone.Start returned null clip.");
                return;
            }

            _sampleRate = _clip.frequency > 0 ? _clip.frequency : requestedSampleRate;
            _clipChannels = Math.Max(1, _clip.channels);
            _frameSamples = Math.Max(160, _sampleRate / 50); // 20ms WebRTC/Opus native frame
            _readBuffer = new float[_frameSamples * _clipChannels];
            _monoBuffer = _clipChannels > 1 ? new float[_frameSamples] : null;
            _lastSamplePos = 0;
            _running = true;
            Debug.Log($"[LiveKitService] 🎙️ BufferedMicrophonePump started ({_sampleRate}Hz, {_clipChannels}ch, {lengthSec}s ring).");
        }

        private void Update()
        {
            if (!_running || _clip == null || _onFrame == null)
                return;

            int currentPos = Microphone.GetPosition(_deviceName);
            if (currentPos < 0)
                return;

            int totalSamples = _clip.samples;
            if (totalSamples <= 0)
                return;

            int available = currentPos - _lastSamplePos;
            if (available < 0)
                available += totalSamples;

            // If we fell behind by more than 0.5s (e.g. app pause/resume), jump near live edge
            int maxLagSamples = _sampleRate / 2;
            if (available > maxLagSamples)
            {
                _lastSamplePos = (currentPos - _frameSamples + totalSamples) % totalSamples;
                available = _frameSamples;
            }

            while (available >= _frameSamples)
            {
                _clip.GetData(_readBuffer, _lastSamplePos);

                if (_clipChannels == 1)
                {
                    _onFrame(_readBuffer, 1, _sampleRate);
                }
                else
                {
                    float invChannels = 1f / _clipChannels;
                    for (int i = 0; i < _frameSamples; i++)
                    {
                        float sum = 0f;
                        int baseIdx = i * _clipChannels;
                        for (int c = 0; c < _clipChannels; c++)
                            sum += _readBuffer[baseIdx + c];
                        _monoBuffer[i] = sum * invChannels;
                    }
                    _onFrame(_monoBuffer, 1, _sampleRate);
                }

                _lastSamplePos = (_lastSamplePos + _frameSamples) % totalSamples;
                available -= _frameSamples;
            }
        }

        internal void End()
        {
            _running = false;
            _onFrame = null;
            if (!string.IsNullOrEmpty(_deviceName))
            {
                try
                {
                    if (Microphone.IsRecording(_deviceName))
                        Microphone.End(_deviceName);
                }
                catch
                {
                    // Ignore stop errors during teardown
                }
            }
            _clip = null;
        }

        private void OnDestroy()
        {
            End();
        }
    }
}
