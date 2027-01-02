#nullable enable

using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.Cinematic
{
    /// <summary>
    /// Small UGUI binding for a controller-owned cinematic RenderTexture. Layout and letterboxing remain
    /// owned by the UI lane; use CinematicLetterbox.Fit math when sizing this view explicitly.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class CinematicRawImageView : MonoBehaviour
    {
        [SerializeField] private CinematicPlaybackController? controller;
        [SerializeField] private RawImage? rawImage;

        private void Awake()
        {
            if (rawImage == null)
            {
                rawImage = GetComponent<RawImage>();
            }
        }

        private void OnEnable()
        {
            if (controller != null)
            {
                controller.DisplayVisibilityChanged += HandleVisibilityChanged;
            }

            ApplyTexture();
            ApplyVisibility(controller != null && controller.IsDisplayVisible);
        }

        private void OnDisable()
        {
            if (controller != null)
            {
                controller.DisplayVisibilityChanged -= HandleVisibilityChanged;
            }
        }

        private void Update()
        {
            if (rawImage != null && rawImage.texture == null)
            {
                ApplyTexture();
            }
        }

        public void Bind(CinematicPlaybackController playbackController)
        {
            if (controller != null)
            {
                controller.DisplayVisibilityChanged -= HandleVisibilityChanged;
            }

            controller = playbackController;
            if (isActiveAndEnabled && controller != null)
            {
                controller.DisplayVisibilityChanged += HandleVisibilityChanged;
            }

            ApplyTexture();
            ApplyVisibility(controller != null && controller.IsDisplayVisible);
        }

        private void ApplyTexture()
        {
            if (rawImage != null && controller != null && controller.OutputTexture != null)
            {
                rawImage.texture = controller.OutputTexture;
            }
        }

        private void HandleVisibilityChanged(bool visible)
        {
            ApplyVisibility(visible);
        }

        private void ApplyVisibility(bool visible)
        {
            if (rawImage != null)
            {
                rawImage.enabled = visible;
            }
        }
    }
}
