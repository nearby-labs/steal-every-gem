#nullable enable

using System;
using StealEveryGem.Core.Bootstrap;
using UnityEngine;
using UnityEngine.Video;

namespace StealEveryGem.Cinematic
{
    /// <summary>
    /// Scene-owned VideoPlayer adapter. Playback is always prepared before the display is revealed;
    /// the exact RenderTexture is owned here so presentation lanes can bind UGUI or world-space displays
    /// without changing gameplay code.
    /// </summary>
    [RequireComponent(typeof(VideoPlayer))]
    public sealed class CinematicPlaybackController : MonoBehaviour, ICinematicPlaybackSink
    {
        [Serializable]
        public sealed class ClipBinding
        {
            public CinematicCueId Cue = CinematicCueId.None;
            public VideoClip? Clip;
            [Tooltip("Optional path below StreamingAssets, used when Clip is not assigned. Example: Cinematics/vault_reveal.webm")]
            public string StreamingAssetsRelativePath = string.Empty;
        }

        [SerializeField] private VideoPlayer? videoPlayer;
        [SerializeField] private AudioSource? audioSource = null;
        [SerializeField] private Renderer? targetRenderer;
        [SerializeField] private CanvasGroup? fadeGroup = null;
        [SerializeField] private ClipBinding[] clips = Array.Empty<ClipBinding>();
        [SerializeField] private int renderTextureWidth = 1920;
        [SerializeField] private int renderTextureHeight = 1080;
        [SerializeField] private bool attachToRuntimeService = true;

        private RenderTexture? _outputTexture;
        private Material? _materialInstance;
        private CinematicPlaybackService? _attachedService;
        private CinematicCueId _activeCue = CinematicCueId.None;
        private bool _preparing;
        private bool _visible;
        private bool _fadingIn;
        private bool _fadingOut;
        private float _fadeInDuration;
        private float _fadeInRemaining;
        private float _fadeOutDuration;
        private float _fadeOutRemaining;

        public event Action<CinematicCueId>? PlaybackStarted;
        public event Action<CinematicCueId, CinematicPlaybackEndReason>? PlaybackEnded;
        public event Action<bool>? DisplayVisibilityChanged;

        public Texture? OutputTexture => _outputTexture;
        public CinematicCueId ActiveCue => _activeCue;
        public bool IsPreparing => _preparing;
        public bool IsDisplayVisible => _visible;

        private void Awake()
        {
            if (videoPlayer == null)
            {
                videoPlayer = GetComponent<VideoPlayer>();
            }

            CreateOutputTexture();
            ConfigurePlayer();

            videoPlayer!.prepareCompleted += HandlePrepareCompleted;
            videoPlayer.loopPointReached += HandleLoopPointReached;
            videoPlayer.errorReceived += HandleErrorReceived;
            SetSurfaceVisible(false);
        }

        private void OnEnable()
        {
            TryAttachService();
        }

        private void Start()
        {
            TryAttachService();
        }

        private void OnDisable()
        {
            if (_attachedService != null)
            {
                _attachedService.DetachSink(this);
                _attachedService = null;
            }
        }

        private void OnDestroy()
        {
            if (videoPlayer != null)
            {
                videoPlayer.prepareCompleted -= HandlePrepareCompleted;
                videoPlayer.loopPointReached -= HandleLoopPointReached;
                videoPlayer.errorReceived -= HandleErrorReceived;
                videoPlayer.targetTexture = null;
            }

            if (_outputTexture != null)
            {
                _outputTexture.Release();
                Destroy(_outputTexture);
                _outputTexture = null;
            }

            if (_materialInstance != null)
            {
                Destroy(_materialInstance);
                _materialInstance = null;
            }
        }

        private void Update()
        {
            if (_fadingIn && fadeGroup != null)
            {
                _fadeInRemaining = Mathf.Max(0f, _fadeInRemaining - Time.unscaledDeltaTime);
                fadeGroup.alpha = 1f - (_fadeInDuration <= 0f ? 0f : _fadeInRemaining / _fadeInDuration);
                if (_fadeInRemaining <= 0f)
                {
                    _fadingIn = false;
                    fadeGroup.alpha = 1f;
                }
            }

            if (_fadingOut && fadeGroup != null)
            {
                _fadeOutRemaining = Mathf.Max(0f, _fadeOutRemaining - Time.unscaledDeltaTime);
                fadeGroup.alpha = _fadeOutDuration <= 0f ? 0f : _fadeOutRemaining / _fadeOutDuration;
                if (_fadeOutRemaining <= 0f)
                {
                    _fadingOut = false;
                    CompleteStop(CinematicPlaybackEndReason.Stopped);
                }
            }
        }

        public CinematicPlaybackAcceptance TryPlay(CinematicPlaybackRequest request)
        {
            if (!request.IsValid)
            {
                return CinematicPlaybackAcceptance.InvalidRequest;
            }

            if (!TryFindBinding(request.Cue, out ClipBinding binding))
            {
                return CinematicPlaybackAcceptance.UnknownCue;
            }

            if (videoPlayer == null)
            {
                return CinematicPlaybackAcceptance.InvalidRequest;
            }

            bool hasClip = binding.Clip != null;
            bool hasUrl = !string.IsNullOrWhiteSpace(binding.StreamingAssetsRelativePath);
            if (!hasClip && !hasUrl)
            {
                Debug.LogWarning($"Cinematic media missing for {request.Cue}: binding has neither a VideoClip nor a StreamingAssets path.", this);
                return CinematicPlaybackAcceptance.MediaMissing;
            }

            string? streamingAssetsUrl = null;
            if (!hasClip)
            {
                streamingAssetsUrl = System.IO.Path.Combine(Application.streamingAssetsPath, binding.StreamingAssetsRelativePath);
                if (IsFileSystemPath(streamingAssetsUrl) && !System.IO.File.Exists(streamingAssetsUrl))
                {
                    Debug.LogWarning($"Cinematic media missing for {request.Cue}: {streamingAssetsUrl}", this);
                    return CinematicPlaybackAcceptance.MediaMissing;
                }
            }

            if (_activeCue != CinematicCueId.None)
            {
                EndActivePlayback(CinematicPlaybackEndReason.Stopped);
            }

            ConfigureAudio(request.AudioEnabled);
            if (hasClip)
            {
                videoPlayer.source = VideoSource.VideoClip;
                videoPlayer.clip = binding.Clip;
            }
            else
            {
                videoPlayer.source = VideoSource.Url;
                videoPlayer.url = streamingAssetsUrl;
            }

            videoPlayer.isLooping = request.Loop;
            _activeCue = request.Cue;
            _preparing = true;
            _fadingIn = false;
            _fadingOut = false;
            _fadeInDuration = request.FadeInSeconds;
            _fadeInRemaining = request.FadeInSeconds;
            SetSurfaceVisible(false);
            videoPlayer.Prepare();
            return CinematicPlaybackAcceptance.Accepted;
        }

        public void Stop(float fadeOutSeconds)
        {
            if (_activeCue == CinematicCueId.None)
            {
                return;
            }

            if (fadeOutSeconds > 0f && fadeGroup != null && _visible && !_preparing)
            {
                _fadeOutDuration = fadeOutSeconds;
                _fadeOutRemaining = fadeOutSeconds;
                _fadingOut = true;
                _fadingIn = false;
                return;
            }

            CompleteStop(CinematicPlaybackEndReason.Stopped);
        }

        /// <summary>Assigns the output texture to a world-space renderer using one material instance.</summary>
        public void BindRenderer(Renderer renderer)
        {
            if (renderer == null)
            {
                throw new ArgumentNullException(nameof(renderer));
            }

            targetRenderer = renderer;
            ApplyRendererTexture();
        }

        private void TryAttachService()
        {
            if (!attachToRuntimeService || _attachedService != null || GameBootstrapper.Current == null)
            {
                return;
            }

            if (GameBootstrapper.Current.Services.TryResolve(out CinematicPlaybackService service))
            {
                if (service.AttachSink(this))
                {
                    _attachedService = service;
                }
                else
                {
                    Debug.LogWarning("CinematicPlaybackController could not attach because another cinematic sink is already registered.", this);
                }
            }
        }

        private static bool IsFileSystemPath(string path)
        {
            return path.IndexOf("://", StringComparison.Ordinal) < 0;
        }

        private bool TryFindBinding(CinematicCueId cue, out ClipBinding binding)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                if (clips[i] != null && clips[i].Cue == cue)
                {
                    binding = clips[i];
                    return true;
                }
            }

            binding = null!;
            return false;
        }

        private void CreateOutputTexture()
        {
            renderTextureWidth = Mathf.Max(2, renderTextureWidth);
            renderTextureHeight = Mathf.Max(2, renderTextureHeight);
            _outputTexture = new RenderTexture(renderTextureWidth, renderTextureHeight, 0, RenderTextureFormat.ARGB32)
            {
                name = "CinematicPlaybackOutput",
                antiAliasing = 1,
                useMipMap = false,
                autoGenerateMips = false,
                useDynamicScale = false
            };
            _outputTexture.Create();
        }

        private void ConfigurePlayer()
        {
            if (videoPlayer == null)
            {
                return;
            }

            videoPlayer.playOnAwake = false;
            videoPlayer.waitForFirstFrame = true;
            videoPlayer.skipOnDrop = true;
            videoPlayer.renderMode = VideoRenderMode.RenderTexture;
            videoPlayer.aspectRatio = VideoAspectRatio.NoScaling;
            videoPlayer.targetTexture = _outputTexture;
        }

        private void ConfigureAudio(bool enabled)
        {
            if (videoPlayer == null)
            {
                return;
            }

            if (audioSource != null)
            {
                videoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
                videoPlayer.controlledAudioTrackCount = 1;
                videoPlayer.EnableAudioTrack(0, enabled);
                videoPlayer.SetTargetAudioSource(0, audioSource);
                audioSource.mute = !enabled;
            }
            else
            {
                videoPlayer.audioOutputMode = VideoAudioOutputMode.Direct;
                videoPlayer.EnableAudioTrack(0, enabled);
                videoPlayer.SetDirectAudioMute(0, !enabled);
            }
        }

        private void ApplyRendererTexture()
        {
            if (targetRenderer == null || _outputTexture == null)
            {
                return;
            }

            if (_materialInstance == null)
            {
                _materialInstance = targetRenderer.material;
            }

            if (_materialInstance != null)
            {
                _materialInstance.mainTexture = _outputTexture;
            }
        }

        private void HandlePrepareCompleted(VideoPlayer player)
        {
            if (!_preparing || _activeCue == CinematicCueId.None)
            {
                return;
            }

            _preparing = false;
            ApplyRendererTexture();
            SetSurfaceVisible(true);
            if (_fadeInDuration > 0f && fadeGroup != null)
            {
                fadeGroup.alpha = 0f;
                _fadingIn = true;
            }
            else if (fadeGroup != null)
            {
                fadeGroup.alpha = 1f;
            }

            CinematicCueId cue = _activeCue;
            player.Play();
            PlaybackStarted?.Invoke(cue);
        }

        private void HandleLoopPointReached(VideoPlayer player)
        {
            if (!player.isLooping)
            {
                EndActivePlayback(CinematicPlaybackEndReason.Completed);
            }
        }

        private void HandleErrorReceived(VideoPlayer player, string message)
        {
            Debug.LogError($"Cinematic playback error for {_activeCue}: {message}", this);
            EndActivePlayback(CinematicPlaybackEndReason.Error);
        }

        private void CompleteStop(CinematicPlaybackEndReason reason)
        {
            EndActivePlayback(reason);
        }

        private void EndActivePlayback(CinematicPlaybackEndReason reason)
        {
            if (_activeCue == CinematicCueId.None)
            {
                return;
            }

            CinematicCueId cue = _activeCue;
            _activeCue = CinematicCueId.None;
            _preparing = false;
            _fadingIn = false;
            _fadingOut = false;
            if (videoPlayer != null)
            {
                videoPlayer.Stop();
            }

            SetSurfaceVisible(false);
            PlaybackEnded?.Invoke(cue, reason);
        }

        private void SetSurfaceVisible(bool visible)
        {
            _visible = visible;
            if (targetRenderer != null)
            {
                targetRenderer.enabled = visible;
            }

            if (fadeGroup != null)
            {
                fadeGroup.blocksRaycasts = visible;
                fadeGroup.interactable = visible;
                if (!visible)
                {
                    fadeGroup.alpha = 0f;
                }
            }

            DisplayVisibilityChanged?.Invoke(visible);
        }
    }
}
