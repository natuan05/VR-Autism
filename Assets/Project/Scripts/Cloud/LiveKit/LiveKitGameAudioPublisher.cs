using System;
using System.Threading;
using System.Threading.Tasks;
using LiveKit;
using LiveKit.Proto;
using UnityEngine;

namespace VRAutism.Cloud.LiveKit
{
    internal interface ILiveKitGameAudioPublication : IDisposable
    {
        Task PublishAsync(RoomConnectionHandle handle);
        void Start();
        bool Unpublish(RoomConnectionHandle handle);
    }

    internal interface ILiveKitGameAudioPublicationFactory
    {
        bool TryCreate(AudioListener listener, out ILiveKitGameAudioPublication publication);
    }

    /// <summary>
    /// Captures mixed headset game audio (local TTS Cache HIT, Live TTS playback, and Unity SFX)
    /// from the active AudioListener and publishes it as a dedicated LiveKit track named "vr_game_audio"
    /// with TrackSource.SourceUnknown so LiveKitAgent's STT/VAD pipeline never subscribes to it.
    /// Activated ONLY when SessionContext.RecordSession == true.
    /// </summary>
    internal sealed class LiveKitGameAudioPublisher
    {
        internal const string TrackName = "vr_game_audio";
        private const int ConnectionWaitAttempts = 50;
        private const int ConnectionWaitMilliseconds = 200;

        private readonly ILiveKitGameAudioPublicationFactory _factory;
        private ILiveKitGameAudioPublication _activePublication;
        private RoomConnectionHandle _activeHandle;
        private PendingPublication _pendingPublication;
        private CancellationTokenSource _enableCancellation;
        private long _operationEpoch;

        internal LiveKitGameAudioPublisher(ILiveKitGameAudioPublicationFactory factory)
        {
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        internal async Task EnableAsync(
            AudioListener audioListener,
            Func<RoomConnectionHandle> currentHandleProvider,
            Func<long, bool> isGenerationCurrent,
            CancellationToken cancellationToken)
        {
            var operation = BeginOperation(cancellationToken);
            try
            {
                await EnableCoreAsync(audioListener, currentHandleProvider, isGenerationCurrent, operation);
            }
            finally
            {
                EndOperation(operation);
            }
        }

        private async Task EnableCoreAsync(
            AudioListener audioListener,
            Func<RoomConnectionHandle> currentHandleProvider,
            Func<long, bool> isGenerationCurrent,
            Operation operation)
        {
            if (audioListener == null)
                audioListener = UnityEngine.Object.FindObjectOfType<AudioListener>();

            if (audioListener == null)
            {
                Debug.LogWarning("[LiveKitService] EnableGameAudioRecording: AudioListener not found in scene.");
                return;
            }

            if (currentHandleProvider == null || !IsOperationCurrent(operation))
                return;

            var currentHandle = currentHandleProvider();
            var waitCount = 0;
            while ((currentHandle == null || !currentHandle.IsConnected) && waitCount < ConnectionWaitAttempts)
            {
                var observedGeneration = currentHandle?.Generation;
                try
                {
                    await Task.Delay(ConnectionWaitMilliseconds, operation.Token);
                }
                catch (OperationCanceledException) when (operation.Token.IsCancellationRequested)
                {
                    return;
                }

                if (!IsOperationCurrent(operation))
                    return;

                if (observedGeneration.HasValue &&
                    isGenerationCurrent != null &&
                    !isGenerationCurrent(observedGeneration.Value))
                    return;

                currentHandle = currentHandleProvider();
                waitCount++;
            }

            if (currentHandle == null || !currentHandle.IsConnected)
            {
                Debug.LogWarning("[LiveKitService] ⚠️ Không thể bật ghi âm Game Audio: Room chưa kết nối.");
                return;
            }

            if (!IsOperationCurrent(operation) ||
                (isGenerationCurrent != null && !isGenerationCurrent(currentHandle.Generation)))
                return;

            if (_activePublication != null || _pendingPublication != null)
            {
                Debug.Log("[LiveKitService] Game Audio recording track is already active.");
                return;
            }

            var capturedHandle = currentHandle;
            ILiveKitGameAudioPublication candidate = null;
            PendingPublication pending = null;
            try
            {
                if (!_factory.TryCreate(audioListener, out candidate) || candidate == null)
                    return;

                pending = new PendingPublication(candidate, capturedHandle);
                _pendingPublication = pending;

                await candidate.PublishAsync(capturedHandle);

                if (!ReferenceEquals(_pendingPublication, pending) || pending.Cleaned)
                    return;

                if (!IsOperationCurrent(operation) ||
                    (isGenerationCurrent != null && !isGenerationCurrent(capturedHandle.Generation)) ||
                    !ReferenceEquals(currentHandleProvider(), capturedHandle) ||
                    !capturedHandle.IsConnected)
                {
                    Cleanup(pending);
                    _pendingPublication = null;
                    return;
                }

                _pendingPublication = null;
                _activePublication = candidate;
                _activeHandle = capturedHandle;
                candidate.Start();
                Debug.Log($"[LiveKitService] 🔊 Đã bật luồng âm thanh ghi hình '{TrackName}' (SourceUnknown).");
            }
            catch (Exception exception)
            {
                if (pending != null)
                {
                    if (ReferenceEquals(_pendingPublication, pending))
                        _pendingPublication = null;
                    Cleanup(pending);
                }
                else if (candidate != null)
                {
                    CleanupPublication(candidate, capturedHandle);
                }

                Debug.LogError($"[LiveKitService] ❌ Lỗi bật ghi âm Game Audio: {exception.Message}");
            }
        }

        internal void Stop()
        {
            CancelPendingEnable();

            var pending = _pendingPublication;
            _pendingPublication = null;
            if (pending != null)
                Cleanup(pending);

            var active = _activePublication;
            var handle = _activeHandle;
            _activePublication = null;
            _activeHandle = null;
            if (active != null)
                CleanupPublication(active, handle);
        }

        private Operation BeginOperation(CancellationToken externalToken)
        {
            CancelPendingEnable();
            var cts = externalToken.CanBeCanceled
                ? CancellationTokenSource.CreateLinkedTokenSource(externalToken)
                : new CancellationTokenSource();
            _enableCancellation = cts;
            return new Operation(++_operationEpoch, cts);
        }

        private void EndOperation(Operation operation)
        {
            if (ReferenceEquals(_enableCancellation, operation.Cts))
                _enableCancellation = null;
            operation.Cts.Dispose();
        }

        private bool IsOperationCurrent(Operation operation) =>
            operation.Epoch == _operationEpoch && !operation.Token.IsCancellationRequested;

        private void CancelPendingEnable()
        {
            _operationEpoch++;
            if (_enableCancellation == null)
                return;

            try
            {
                _enableCancellation.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private static void Cleanup(PendingPublication pending)
        {
            if (pending == null || pending.Cleaned)
                return;
            pending.Cleaned = true;
            CleanupPublication(pending.Publication, pending.Handle);
        }

        private static void CleanupPublication(
            ILiveKitGameAudioPublication publication,
            RoomConnectionHandle handle)
        {
            if (publication == null)
                return;

            var unpublished = false;
            try
            {
                unpublished = publication.Unpublish(handle);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Game Audio unpublish cleanup notice: {exception.Message}");
            }

            if (!unpublished && handle != null)
            {
                try
                {
                    publication.Unpublish(handle);
                }
                catch (Exception exception)
                {
                    Debug.LogWarning($"[LiveKitService] Game Audio unpublish retry notice: {exception.Message}");
                }
            }

            try
            {
                publication.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Game Audio dispose cleanup notice: {exception.Message}");
            }
        }

        private sealed class PendingPublication
        {
            internal readonly ILiveKitGameAudioPublication Publication;
            internal readonly RoomConnectionHandle Handle;
            internal bool Cleaned;

            internal PendingPublication(ILiveKitGameAudioPublication publication, RoomConnectionHandle handle)
            {
                Publication = publication;
                Handle = handle;
            }
        }

        private readonly struct Operation
        {
            internal readonly long Epoch;
            internal readonly CancellationTokenSource Cts;
            internal CancellationToken Token => Cts.Token;

            internal Operation(long epoch, CancellationTokenSource cts)
            {
                Epoch = epoch;
                Cts = cts;
            }
        }
    }

    internal sealed class LiveKitGameAudioPublicationFactory : ILiveKitGameAudioPublicationFactory
    {
        public bool TryCreate(AudioListener listener, out ILiveKitGameAudioPublication publication)
        {
            publication = null;
            if (listener == null)
                return false;

            try
            {
                var rtcSource = new GameAudioRtcSource(listener);
                publication = new LiveKitGameAudioPublication(rtcSource);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogError($"[LiveKitService] Không thể khởi tạo GameAudioRtcSource: {exception.Message}");
                return false;
            }
        }
    }

    internal sealed class LiveKitGameAudioPublication : ILiveKitGameAudioPublication
    {
        private readonly GameAudioRtcSource _audioSource;
        private LocalAudioTrack _localAudioTrack;
        private RoomConnectionHandle _publishedHandle;
        private bool _unpublished;
        private bool _disposed;

        internal LiveKitGameAudioPublication(GameAudioRtcSource audioSource)
        {
            _audioSource = audioSource ?? throw new ArgumentNullException(nameof(audioSource));
        }

        public async Task PublishAsync(RoomConnectionHandle handle)
        {
            _publishedHandle = handle ?? throw new ArgumentNullException(nameof(handle));
            _localAudioTrack = LocalAudioTrack.CreateAudioTrack(
                LiveKitGameAudioPublisher.TrackName,
                _audioSource,
                handle.SdkRoom);

            var options = new TrackPublishOptions
            {
                // MUST remain SourceUnknown (NEVER SourceMicrophone) so LiveKitAgent STT/VAD ignores it.
                Source = TrackSource.SourceUnknown,
                AudioEncoding = new AudioEncoding { MaxBitrate = 96000 },
                Dtx = false,
                Red = true
            };

            await handle.Adapter.PublishAudioTrackAsync(_localAudioTrack, options);
        }

        public void Start()
        {
            _audioSource.Start();
        }

        public bool Unpublish(RoomConnectionHandle handle)
        {
            if (_unpublished || _localAudioTrack == null || handle == null)
                return true;

            try
            {
                handle.Adapter.UnpublishAudioTrack(_localAudioTrack);
                _unpublished = true;
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Game Audio unpublish notice: {exception.Message}");
                return false;
            }
        }

        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            if (!_unpublished && _localAudioTrack != null && _publishedHandle != null)
                Unpublish(_publishedHandle);

            try
            {
                _audioSource.Stop();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Game Audio stop notice: {exception.Message}");
            }

            try
            {
                _audioSource.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"[LiveKitService] Game Audio source dispose notice: {exception.Message}");
            }
        }
    }

    /// <summary>
    /// RtcAudioSource implementation that taps Unity's active AudioListener read-only
    /// via GameAudioTapBehaviour.OnAudioFilterRead without mutating headset playback.
    /// </summary>
    internal sealed class GameAudioRtcSource : RtcAudioSource
    {
        private readonly AudioListener _listener;
        private GameAudioTapBehaviour _tapBehaviour;
        private bool _tapStarted;
        private bool _disposed;

        public override event Action<float[], int, int> AudioRead;

        internal GameAudioRtcSource(AudioListener listener)
            : base(RtcAudioSourceType.AudioSourceCustom)
        {
            _listener = listener ?? throw new ArgumentNullException(nameof(listener));
        }

        private void HandleAudioRead(float[] data, int channels, int sampleRate)
        {
            AudioRead?.Invoke(data, channels, sampleRate);
        }

        public override void Start()
        {
            base.Start();
            if (_tapStarted || _listener == null)
                return;

            _tapBehaviour = _listener.gameObject.AddComponent<GameAudioTapBehaviour>();
            _tapBehaviour.AudioRead += HandleAudioRead;
            _tapStarted = true;
        }

        public override void Stop()
        {
            base.Stop();
            if (!_tapStarted)
                return;

            if (_tapBehaviour != null)
            {
                _tapBehaviour.AudioRead -= HandleAudioRead;
                UnityEngine.Object.Destroy(_tapBehaviour);
                _tapBehaviour = null;
            }
            _tapStarted = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (!_disposed && disposing)
                Stop();
            _disposed = true;
            base.Dispose(disposing);
        }
    }

    /// <summary>
    /// Read-only tap attached to AudioListener GameObject only while session recording is active.
    /// Never modifies data[] to avoid affecting or echoing headset playback.
    /// </summary>
    internal sealed class GameAudioTapBehaviour : MonoBehaviour
    {
        public event Action<float[], int, int> AudioRead;
        private int _sampleRate;

        private void OnEnable()
        {
            _sampleRate = AudioSettings.outputSampleRate;
            AudioSettings.OnAudioConfigurationChanged += HandleAudioConfigurationChanged;
        }

        private void OnDisable()
        {
            AudioSettings.OnAudioConfigurationChanged -= HandleAudioConfigurationChanged;
        }

        private void HandleAudioConfigurationChanged(bool deviceWasChanged)
        {
            _sampleRate = AudioSettings.outputSampleRate;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            // Runs on Unity audio thread — read-only pass-through, zero mutations to data[]
            AudioRead?.Invoke(data, channels, _sampleRate);
        }

        private void OnDestroy()
        {
            AudioRead = null;
        }
    }
}

