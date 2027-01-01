#nullable enable

using System;
using System.Collections.Generic;
using StealEveryGem.Core.Bootstrap;
using StealEveryGem.Core.Events;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using UnityEngine;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Menu and overlay state machine. Run/session/network transitions are delegated to IGameFlowUiGateway when the
    /// integration owner registers one; the isolated fallback implements only local pause and quit behavior.
    /// </summary>
    public sealed class MenuStateService : IInitializableService, IShutdownService
    {
        private IEventBus? _events;
        private IGameClock? _clock;
        private IGameFlowUiGateway? _gateway;
        private UiMenuState _returnState = UiMenuState.Title;
        private bool _fallbackPaused;
        private double _timeScaleBeforePause = 1.0;

        public UiMenuState CurrentState { get; private set; } = UiMenuState.Title;

        public string StatusMessage { get; private set; } = string.Empty;

        public int StateVersion { get; private set; }

        public GameFlowCapabilities Capabilities
        {
            get
            {
                if (_gateway != null)
                {
                    return _gateway.Capabilities;
                }

                return GameFlowCapabilities.Pause | GameFlowCapabilities.Quit;
            }
        }

        public void Initialize(GameRuntimeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            _events = context.Events;
            _clock = context.Clock;
            IReadOnlyList<IGameFlowUiGateway> gateways = context.Services.ResolveAll<IGameFlowUiGateway>();
            if (gateways.Count > 0)
            {
                _gateway = gateways[0];
            }
        }

        public void Shutdown()
        {
            if (_fallbackPaused)
            {
                ResumeFallbackPause();
            }
        }

        public void SetGameplay()
        {
            SetState(UiMenuState.Gameplay, string.Empty);
        }

        public void TogglePause()
        {
            if (CurrentState == UiMenuState.Pause)
            {
                Resume();
                return;
            }

            if (CurrentState == UiMenuState.Gameplay || CurrentState == UiMenuState.Hidden)
            {
                Pause();
            }
        }

        public void Pause()
        {
            string error = string.Empty;
            if (!TryPause(true, out error))
            {
                SetState(CurrentState, error);
                return;
            }

            SetState(UiMenuState.Pause, string.Empty);
        }

        public void Resume()
        {
            string error = string.Empty;
            if (!TryPause(false, out error))
            {
                SetState(CurrentState, error);
                return;
            }

            SetState(UiMenuState.Gameplay, string.Empty);
        }

        public void OpenSettings()
        {
            if (CurrentState != UiMenuState.Settings)
            {
                _returnState = CurrentState;
            }

            SetState(UiMenuState.Settings, string.Empty);
        }

        public void CloseSettings()
        {
            SetState(_returnState == UiMenuState.Settings ? UiMenuState.Title : _returnState, string.Empty);
        }

        public void OpenCredits()
        {
            SetState(UiMenuState.Credits, string.Empty);
        }

        public void OpenFacetBoard()
        {
            if (CurrentState != UiMenuState.FacetBoard)
            {
                _returnState = CurrentState;
            }

            SetState(UiMenuState.FacetBoard, string.Empty);
        }

        public void OpenRareGemCase()
        {
            if (CurrentState != UiMenuState.RareGemCase)
            {
                _returnState = CurrentState;
            }

            SetState(UiMenuState.RareGemCase, string.Empty);
        }

        public void CloseOverlay()
        {
            if (CurrentState == UiMenuState.FacetBoard || CurrentState == UiMenuState.RareGemCase || CurrentState == UiMenuState.Credits)
            {
                SetState(_returnState == CurrentState ? UiMenuState.Gameplay : _returnState, string.Empty);
                return;
            }

            if (CurrentState == UiMenuState.Settings)
            {
                CloseSettings();
                return;
            }

            if (CurrentState == UiMenuState.Pause)
            {
                Resume();
            }
        }

        public void StartNewVault()
        {
            if (!HasCapability(GameFlowCapabilities.NewVault))
            {
                SetState(CurrentState, "New vault startup requires the game-flow integration service.");
                return;
            }

            string error = string.Empty;
            if (_gateway != null && _gateway.TryStartNewVault(out error))
            {
                SetState(UiMenuState.Gameplay, string.Empty);
            }
            else
            {
                SetState(CurrentState, string.IsNullOrWhiteSpace(error) ? "Unable to start a new vault." : error);
            }
        }

        public void ContinueRun()
        {
            if (!HasCapability(GameFlowCapabilities.Continue))
            {
                SetState(CurrentState, "Continue requires a save-aware game-flow integration service.");
                return;
            }

            string error = string.Empty;
            if (_gateway != null && _gateway.TryContinue(out error))
            {
                SetState(UiMenuState.Gameplay, string.Empty);
            }
            else
            {
                SetState(CurrentState, string.IsNullOrWhiteSpace(error) ? "Unable to continue." : error);
            }
        }

        public void OpenCoopLobby()
        {
            if (!HasCapability(GameFlowCapabilities.Coop))
            {
                SetState(CurrentState, "Co-op lobby requires the netcode integration service.");
                return;
            }

            string error = string.Empty;
            if (_gateway != null && _gateway.TryOpenCoopLobby(out error))
            {
                SetState(UiMenuState.CoopLobby, string.Empty);
            }
            else
            {
                SetState(CurrentState, string.IsNullOrWhiteSpace(error) ? "Unable to open the co-op lobby." : error);
            }
        }

        public void OpenLeaderboards()
        {
            if (!HasCapability(GameFlowCapabilities.Leaderboards))
            {
                SetState(CurrentState, "Leaderboards require the online services integration.");
                return;
            }

            string error = string.Empty;
            if (_gateway != null && _gateway.TryOpenLeaderboards(out error))
            {
                SetState(UiMenuState.Leaderboard, string.Empty);
            }
            else
            {
                SetState(CurrentState, string.IsNullOrWhiteSpace(error) ? "Unable to open leaderboards." : error);
            }
        }

        public void ReturnToTitle()
        {
            if (!HasCapability(GameFlowCapabilities.ReturnToTitle))
            {
                SetState(UiMenuState.Title, "Run shutdown is not integrated; showing title state only.");
                return;
            }

            string error = string.Empty;
            if (_gateway != null && _gateway.TryReturnToTitle(out error))
            {
                SetState(UiMenuState.Title, string.Empty);
            }
            else
            {
                SetState(CurrentState, string.IsNullOrWhiteSpace(error) ? "Unable to return to title." : error);
            }
        }

        public void QuitGame()
        {
            string error = string.Empty;
            if (_gateway != null)
            {
                if (_gateway.TryQuit(out error))
                {
                    return;
                }

                SetState(CurrentState, string.IsNullOrWhiteSpace(error) ? "Unable to quit." : error);
                return;
            }

#if UNITY_EDITOR
            SetState(CurrentState, "Quit is unavailable inside the Unity editor.");
#else
            Application.Quit();
#endif
        }

        public bool HasCapability(GameFlowCapabilities capability)
        {
            return (Capabilities & capability) == capability;
        }

        private bool TryPause(bool paused, out string error)
        {
            if (_gateway != null)
            {
                if ((Capabilities & GameFlowCapabilities.Pause) == 0)
                {
                    error = "Pausing is controlled by the networked session and is unavailable.";
                    return false;
                }

                return _gateway.TrySetPaused(paused, out error);
            }

            if (_clock == null)
            {
                error = "Game clock unavailable.";
                return false;
            }

            if (paused)
            {
                if (!_fallbackPaused)
                {
                    _timeScaleBeforePause = _clock.TimeScale;
                    _clock.SetTimeScale(0.0);
                    _fallbackPaused = true;
                }
            }
            else
            {
                ResumeFallbackPause();
            }

            error = string.Empty;
            return true;
        }

        private void ResumeFallbackPause()
        {
            if (_clock != null && _fallbackPaused)
            {
                _clock.SetTimeScale(_timeScaleBeforePause);
            }

            _fallbackPaused = false;
        }

        private void SetState(UiMenuState state, string statusMessage)
        {
            UiMenuState previous = CurrentState;
            CurrentState = state;
            StatusMessage = statusMessage ?? string.Empty;
            StateVersion++;
            _events?.Publish(new MenuStateChangedEvent(previous, state, StatusMessage));
        }
    }
}
