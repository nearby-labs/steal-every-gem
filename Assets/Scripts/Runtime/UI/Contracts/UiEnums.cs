#nullable enable

namespace StealEveryGem.UI
{
    public enum UiNumberFormatMode
    {
        Compact = 0,
        Full = 1,
        Scientific = 2
    }

    public enum UiTutorialVerbosity
    {
        Full = 0,
        NewMechanicsOnly = 1,
        Off = 2
    }

    public enum UiUseMode
    {
        Hold = 0,
        Toggle = 1
    }

    public enum UiOutlineMode
    {
        On = 0,
        Reduced = 1,
        Off = 2
    }

    public enum UiInputGlyphStyle
    {
        Auto = 0,
        TextOnly = 1
    }

    public enum UiControlScheme
    {
        Unknown = 0,
        KeyboardMouse = 1,
        Gamepad = 2,
        Touch = 3,
        Joystick = 4,
        Xr = 5
    }

    public enum UiMenuState
    {
        Hidden = 0,
        Title = 1,
        Gameplay = 2,
        Pause = 3,
        Settings = 4,
        Credits = 5,
        FacetBoard = 6,
        RareGemCase = 7,
        Leaderboard = 8,
        CoopLobby = 9
    }

    public enum UiToastKind
    {
        Information = 0,
        Objective = 1,
        Achievement = 2,
        Purchase = 3,
        RareGem = 4,
        Warning = 5
    }

    public enum UiToastPlacement
    {
        BottomRight = 0,
        TopCenter = 1
    }

    public enum PromptInputKind
    {
        None = 0,
        Primary = 1,
        Secondary = 2,
        Interact = 3,
        Cancel = 4,
        Custom = 5
    }

    public enum FacetNodeVisualState
    {
        Hidden = 0,
        Locked = 1,
        UncutUnaffordable = 2,
        UncutAffordable = 3,
        Cut = 4
    }

    public enum FacetBoardFilter
    {
        All = 0,
        Affordable = 1,
        Uncut = 2,
        Tools = 3,
        Economy = 4,
        Automation = 5
    }
}
