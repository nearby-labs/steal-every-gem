#nullable enable

using System.Collections.Generic;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Services;
using UnityEngine;
using UnityEngine.UI;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Contextual black-market offer detail panel. It appears only while the interaction prompt targets a shop plaque
    /// using the shop:&lt;offerId&gt; contract and presents cost/effect data owned by economy/presentation adapters.
    /// </summary>
    public sealed class ShopOfferDetailsView : MonoBehaviour
    {
        private const string ShopPrefix = "shop:";

        private InteractionPromptStateService? _prompts;
        private IEconomyService? _economy;
        private IShopOfferPresentationProvider? _presentationProvider;
        private UiFormattingService? _formatting;
        private IUiSettingsService? _settings;
        private int _lastPromptVersion = -1;
        private int _lastSettingsVersion = -1;
        private string _activeOfferId = string.Empty;

        private RectTransform? _root;
        private RectTransform? _panel;
        private Text? _title;
        private Text? _category;
        private Text? _cost;
        private Text? _primaryEffect;
        private Text? _secondaryEffect;
        private Text? _status;

        public void Build(Transform parent)
        {
            _root = UiFactory.Stretch("Shop Offer Details", parent);
            _panel = UiFactory.CreateRect("Panel", _root, new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(1.0f, 0.5f), new Vector2(330.0f, 250.0f), new Vector2(-28.0f, 0.0f));
            Image image = UiFactory.CreateImage("Background", _panel, UiTheme.Panel);
            StretchFill(image.rectTransform);
            _title = UiFactory.CreateText("Title", _panel, string.Empty, 22, UiTheme.TextPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_title, 0.80f, 0.96f, 16.0f);
            _category = UiFactory.CreateText("Category", _panel, string.Empty, 13, UiTheme.TextMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_category, 0.70f, 0.81f, 16.0f);
            _cost = UiFactory.CreateText("Cost", _panel, string.Empty, 19, UiTheme.Brass, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_cost, 0.55f, 0.70f, 16.0f);
            _primaryEffect = UiFactory.CreateText("Primary", _panel, string.Empty, 15, UiTheme.TextPrimary, TextAnchor.UpperCenter);
            _primaryEffect.horizontalOverflow = HorizontalWrapMode.Wrap;
            AnchorText(_primaryEffect, 0.34f, 0.56f, 20.0f);
            _secondaryEffect = UiFactory.CreateText("Secondary", _panel, string.Empty, 14, UiTheme.TextMuted, TextAnchor.UpperCenter);
            _secondaryEffect.horizontalOverflow = HorizontalWrapMode.Wrap;
            AnchorText(_secondaryEffect, 0.18f, 0.36f, 20.0f);
            _status = UiFactory.CreateText("Status", _panel, string.Empty, 13, UiTheme.Warning, TextAnchor.MiddleCenter, FontStyle.Bold);
            AnchorText(_status, 0.02f, 0.17f, 16.0f);
            _panel.gameObject.SetActive(false);
            gameObject.SetActive(false);
        }

        public void Bind(InteractionPromptStateService prompts, IEconomyService? economy, IServiceResolver services, UiFormattingService formatting, IUiSettingsService settings)
        {
            _prompts = prompts;
            _economy = economy;
            _formatting = formatting;
            _settings = settings;
            IReadOnlyList<IShopOfferPresentationProvider> providers = services.ResolveAll<IShopOfferPresentationProvider>();
            _presentationProvider = providers.Count > 0 ? providers[0] : null;
            _lastPromptVersion = -1;
            _lastSettingsVersion = -1;
        }

        public void SetGameplayVisible(bool visible)
        {
            if (_root != null)
            {
                _root.gameObject.SetActive(visible);
            }
        }

        private void Update()
        {
            if (_prompts == null || _settings == null || _formatting == null)
            {
                return;
            }

            if (_prompts.StateVersion == _lastPromptVersion && _settings.Version == _lastSettingsVersion)
            {
                return;
            }

            _lastPromptVersion = _prompts.StateVersion;
            _lastSettingsVersion = _settings.Version;
            Apply(_prompts.CaptureSnapshot(), _settings.Current);
        }

        private void Apply(InteractionPromptSnapshot prompt, UiSettingsSnapshot settings)
        {
            if (_panel == null || _title == null || _category == null || _cost == null || _primaryEffect == null || _secondaryEffect == null || _status == null || _formatting == null)
            {
                return;
            }

            string offerId = ExtractOfferId(prompt.TargetId);
            bool visible = prompt.Visible && !string.IsNullOrWhiteSpace(offerId);
            _panel.gameObject.SetActive(visible);
            if (!visible)
            {
                _activeOfferId = string.Empty;
                return;
            }

            _activeOfferId = offerId;
            ShopOffer offer = null;
            bool hasOffer = _economy != null && _economy.TryGetOffer(offerId, out offer);
            ShopOfferPresentation presentation = default;
            bool hasPresentation = _presentationProvider != null && _presentationProvider.TryGetPresentation(offerId, _prompts != null ? _prompts.LocalPlayerIndex : 0, out presentation);

            _title.text = hasPresentation && !string.IsNullOrWhiteSpace(presentation.Title)
                ? presentation.Title
                : UiTextUtility.HumanizeIdentifier(offerId, "Offer");
            _category.text = hasPresentation && !string.IsNullOrWhiteSpace(presentation.Category) ? presentation.Category.ToUpperInvariant() : "BLACK MARKET";
            _cost.text = hasOffer ? _formatting.FormatDollarCents(offer!.CostCents, settings.NumberFormat) : "OFFER UNAVAILABLE";
            _primaryEffect.text = hasPresentation && !string.IsNullOrWhiteSpace(presentation.PrimaryEffectLine) ? presentation.PrimaryEffectLine : "Effect preview requires shop presentation data.";
            _secondaryEffect.text = hasPresentation ? presentation.SecondaryEffectLine : string.Empty;
            string status = string.Empty;
            if (hasPresentation && presentation.IsOwned)
            {
                status = "ALREADY OWNED";
            }
            else if (hasPresentation && presentation.IsLocked)
            {
                status = string.IsNullOrWhiteSpace(presentation.LockedReason) ? "LOCKED" : presentation.LockedReason;
            }
            else if (!prompt.CanInteract)
            {
                status = prompt.ReasonLabel;
            }

            _status.text = status;
            _status.gameObject.SetActive(!string.IsNullOrWhiteSpace(status));
        }

        private static string ExtractOfferId(string targetId)
        {
            if (string.IsNullOrWhiteSpace(targetId) || !targetId.StartsWith(ShopPrefix, System.StringComparison.Ordinal))
            {
                return string.Empty;
            }

            return targetId.Substring(ShopPrefix.Length);
        }

        private static void AnchorText(Text text, float yMin, float yMax, float inset)
        {
            text.rectTransform.anchorMin = new Vector2(0.0f, yMin);
            text.rectTransform.anchorMax = new Vector2(1.0f, yMax);
            text.rectTransform.offsetMin = new Vector2(inset, 0.0f);
            text.rectTransform.offsetMax = new Vector2(-inset, 0.0f);
        }

        private static void StretchFill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
