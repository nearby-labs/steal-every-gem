#nullable enable

using System;
using StealEveryGem.Core.Services;
using StealEveryGem.Core.Time;
using StealEveryGem.Data;
using UnityEngine.InputSystem;

namespace StealEveryGem.UI
{
    /// <summary>
    /// Resolves compact text glyphs for the active input scheme. Text glyphs are deliberate original presentation and
    /// remain readable even before icon art exists; the style setting can force text everywhere.
    /// </summary>
    public sealed class InputGlyphService : ITickableService
    {
        private readonly IUiSettingsService? _settings;

        public InputGlyphService()
        {
        }

        public InputGlyphService(IUiSettingsService? settings)
        {
            _settings = settings;
        }

        public UiControlScheme ActiveScheme { get; private set; } = UiControlScheme.Unknown;

        public void Tick(GameTick tick)
        {
            UiControlScheme detected = DetectUpdatedScheme();
            if (detected != UiControlScheme.Unknown)
            {
                ActiveScheme = detected;
            }
        }

        public void NotifyActiveScheme(UiControlScheme scheme)
        {
            if (scheme != UiControlScheme.Unknown)
            {
                ActiveScheme = scheme;
            }
        }

        public string GetGlyph(PromptInputKind kind, UiInputGlyphStyle style)
        {
            if (style == UiInputGlyphStyle.TextOnly)
            {
                switch (kind)
                {
                    case PromptInputKind.Primary:
                        return "PRIMARY";
                    case PromptInputKind.Secondary:
                        return "SECONDARY";
                    case PromptInputKind.Interact:
                        return "INTERACT";
                    case PromptInputKind.Cancel:
                        return "CANCEL";
                    case PromptInputKind.Custom:
                        return "INPUT";
                    default:
                        return string.Empty;
                }
            }

            return GetInputLabel(kind);
        }

        public string GetInputLabel(PromptInputKind kind, string customText = "")
        {
            if (kind == PromptInputKind.Custom)
            {
                return customText ?? string.Empty;
            }

            UiControlScheme scheme = ActiveScheme == UiControlScheme.Unknown ? UiControlScheme.KeyboardMouse : ActiveScheme;
            bool gamepad = scheme == UiControlScheme.Gamepad;
            switch (kind)
            {
                case PromptInputKind.Primary:
                    return gamepad ? "RT" : scheme == UiControlScheme.Touch ? "TAP" : "CLICK";
                case PromptInputKind.Secondary:
                    return gamepad ? "LT" : scheme == UiControlScheme.Touch ? "HOLD" : "RMB";
                case PromptInputKind.Interact:
                    return gamepad ? "A" : scheme == UiControlScheme.Touch ? "TAP" : "E";
                case PromptInputKind.Cancel:
                    return gamepad ? "B" : "ESC";
                default:
                    return string.Empty;
            }
        }

        public string GetBoardPreviousLabel()
        {
            return ActiveScheme == UiControlScheme.Gamepad ? "LB" : "Q";
        }

        public string GetBoardNextLabel()
        {
            return ActiveScheme == UiControlScheme.Gamepad ? "RB" : "R";
        }

        public string GetConfirmLabel()
        {
            return ActiveScheme == UiControlScheme.Gamepad ? "A" : "ENTER";
        }

        public string GetPauseLabel()
        {
            return ActiveScheme == UiControlScheme.Gamepad ? "START" : "ESC";
        }

        public bool ShouldShowGlyphs()
        {
            return _settings == null || _settings.Current.ShowInputGlyphs;
        }

        public static string GetToolVerbText(ToolInteractionVerb verb)
        {
            switch (verb)
            {
                case ToolInteractionVerb.ClickGrab:
                    return "GRAB";
                case ToolInteractionVerb.ClickScoop:
                    return "SCOOP";
                case ToolInteractionVerb.ClickThrow:
                    return "THROW";
                case ToolInteractionVerb.ClickFire:
                    return "FIRE";
                case ToolInteractionVerb.HoldSuck:
                    return "VACUUM";
                case ToolInteractionVerb.HoldPoint:
                    return "POINT";
                default:
                    return "USE";
            }
        }

        public static bool IsHoldVerb(ToolInteractionVerb verb)
        {
            return verb == ToolInteractionVerb.HoldSuck || verb == ToolInteractionVerb.HoldPoint;
        }

        private static UiControlScheme DetectUpdatedScheme()
        {
            UiControlScheme detected = UiControlScheme.Unknown;
            for (int i = 0; i < InputSystem.devices.Count; i++)
            {
                InputDevice device = InputSystem.devices[i];
                if (!device.wasUpdatedThisFrame)
                {
                    continue;
                }

                if (device is Gamepad)
                {
                    return UiControlScheme.Gamepad;
                }

                if (device is Keyboard || device is Mouse)
                {
                    detected = UiControlScheme.KeyboardMouse;
                }
                else if (device is Touchscreen)
                {
                    detected = UiControlScheme.Touch;
                }
                else if (device is Joystick)
                {
                    detected = UiControlScheme.Joystick;
                }
                else if (!string.IsNullOrEmpty(device.layout) && device.layout.IndexOf("XR", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    detected = UiControlScheme.Xr;
                }
            }

            return detected;
        }
    }
}
