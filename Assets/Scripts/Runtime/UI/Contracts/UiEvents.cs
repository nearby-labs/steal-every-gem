#nullable enable

namespace StealEveryGem.UI
{
    public readonly struct UiSettingsChangedEvent
    {
        public UiSettingsChangedEvent(UiSettingsSnapshot before, UiSettingsSnapshot after)
        {
            Before = before;
            After = after;
        }

        public UiSettingsSnapshot Before { get; }

        public UiSettingsSnapshot After { get; }
    }

    public readonly struct HudStateChangedEvent
    {
        public HudStateChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }

    public readonly struct ObjectiveFeedChangedEvent
    {
        public ObjectiveFeedChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }

    public readonly struct ToastQueueChangedEvent
    {
        public ToastQueueChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }

    public readonly struct HotbarStateChangedEvent
    {
        public HotbarStateChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }

    public readonly struct InteractionPromptChangedEvent
    {
        public InteractionPromptChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }

    public readonly struct MenuStateChangedEvent
    {
        public MenuStateChangedEvent(UiMenuState previousState, UiMenuState currentState, string statusMessage)
        {
            PreviousState = previousState;
            CurrentState = currentState;
            StatusMessage = statusMessage ?? string.Empty;
        }

        public UiMenuState PreviousState { get; }

        public UiMenuState CurrentState { get; }

        public string StatusMessage { get; }
    }

    public readonly struct FacetBoardStateChangedEvent
    {
        public FacetBoardStateChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }

    public readonly struct RareGemCaseStateChangedEvent
    {
        public RareGemCaseStateChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }

    public readonly struct FloatingGemTextStateChangedEvent
    {
        public FloatingGemTextStateChangedEvent(int stateVersion)
        {
            StateVersion = stateVersion;
        }

        public int StateVersion { get; }
    }
}
