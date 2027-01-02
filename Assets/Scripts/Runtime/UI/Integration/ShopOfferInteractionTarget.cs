#nullable enable

using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Contracts;
using StealEveryGem.Core.Services;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Functional black-market interaction binding for a physical offer plaque/prop. Prices, ownership rules, and
    /// purchase execution stay inside IEconomyService; optional IShopOfferPresentationProvider supplies richer copy.
    /// </summary>
    public sealed class ShopOfferInteractionTarget : MonoBehaviour, IInteractionTarget
    {
        [SerializeField] private string offerId = string.Empty;
        [SerializeField] private string interactionIdOverride = string.Empty;

        private IEconomyService? _economy;
        private IShopOfferPresentationProvider? _presentation;
        private bool _servicesResolved;

        public string OfferId
        {
            get => offerId;
            set => offerId = value ?? string.Empty;
        }

        public string InteractionId => string.IsNullOrWhiteSpace(interactionIdOverride) ? "shop:" + offerId : interactionIdOverride;

        public InteractionKind Kind => InteractionKind.Shop;

        public string GetPrompt(PlayerInteractionContext context)
        {
            ShopOffer offer;
            ShopOfferPresentation presentation;
            bool hasPresentation = TryGetPresentation(context.PlayerIndex, out presentation);
            if (hasPresentation && presentation.IsOwned)
            {
                return "OWNED";
            }

            if (hasPresentation && presentation.IsLocked)
            {
                return "LOCKED";
            }

            if (!TryGetEconomy() || !_economy!.TryGetOffer(offerId, out offer))
            {
                return "UNAVAILABLE";
            }

            return "BUY";
        }

        public InteractionAvailability Evaluate(PlayerInteractionContext context)
        {
            if (string.IsNullOrWhiteSpace(offerId))
            {
                return InteractionAvailability.Unavailable("No shop offer is assigned.");
            }

            if (!TryGetEconomy())
            {
                return InteractionAvailability.Unavailable("Economy service unavailable.");
            }

            ShopOffer offer;
            if (!_economy!.TryGetOffer(offerId, out offer))
            {
                return InteractionAvailability.Unavailable("Unknown offer.");
            }

            ShopOfferPresentation presentation;
            if (TryGetPresentation(context.PlayerIndex, out presentation))
            {
                if (presentation.IsOwned)
                {
                    return InteractionAvailability.Unavailable("Already owned.");
                }

                if (presentation.IsLocked)
                {
                    return InteractionAvailability.Unavailable(string.IsNullOrWhiteSpace(presentation.LockedReason) ? "Locked." : presentation.LockedReason);
                }
            }

            var cost = new CurrencyAmount(CurrencyKind.Dollars, offer.CostCents);
            if (!_economy.SharedWallet.CanAfford(cost))
            {
                long shortfall = offer.CostCents - _economy.SharedWallet.GetBalance(CurrencyKind.Dollars);
                return InteractionAvailability.Unavailable("Need " + FormatDollars(shortfall) + " more.");
            }

            return InteractionAvailability.Available;
        }

        public InteractionResult Interact(PlayerInteractionContext context)
        {
            InteractionAvailability availability = Evaluate(context);
            if (!availability.CanInteract)
            {
                return new InteractionResult(false, true, availability.UnavailableReason);
            }

            PurchaseResult result = _economy!.TryPurchase(offerId, context.PlayerIndex);
            if (!result.Completed)
            {
                return new InteractionResult(false, true, string.IsNullOrWhiteSpace(result.FailureReason) ? "Purchase failed." : result.FailureReason);
            }

            return new InteractionResult(true, true, "Purchased");
        }

        private bool TryGetEconomy()
        {
            ResolveServices();
            return _economy != null;
        }

        private bool TryGetPresentation(int playerIndex, out ShopOfferPresentation presentation)
        {
            ResolveServices();
            if (_presentation != null)
            {
                return _presentation.TryGetPresentation(offerId, playerIndex, out presentation);
            }

            presentation = default;
            return false;
        }

        private void ResolveServices()
        {
            if (_servicesResolved)
            {
                return;
            }

            GameRuntime? runtime = GameBootstrapper.Current;
            if (runtime == null)
            {
                return;
            }

            _servicesResolved = true;
            IServiceResolver services = runtime.Services;
            services.TryResolve(out _economy);
            IReadOnlyList<IShopOfferPresentationProvider> providers = services.ResolveAll<IShopOfferPresentationProvider>();
            if (providers.Count > 0)
            {
                _presentation = providers[0];
            }
        }

        private static string FormatDollars(long cents)
        {
            decimal dollars = cents / 100m;
            return "$" + dollars.ToString("N2");
        }
    }
}
