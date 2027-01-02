#nullable enable

using System.Globalization;
using StealEveryGem.PlayableCore;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StealEveryGem.VerticalSlice
{
    internal enum FacetsBoardCommand
    {
        None,
        Close,
        Cut,
    }

    /// <summary>
    /// Full-screen FACETS board. Input is hit-tested through the Input System because IMGUI
    /// controls receive no events when the legacy input manager is disabled, as it is here.
    /// </summary>
    internal sealed class FacetsBoardView
    {
        private const float ReferenceWidth = 1600f;
        private const float ReferenceHeight = 900f;

        private static readonly Color Gold = new Color(1f, 0.78f, 0.26f);
        private static readonly Color Ink = new Color(0.9f, 0.95f, 1f);
        private static readonly Color Muted = new Color(0.55f, 0.63f, 0.7f);
        private static readonly Color[] StoneColors =
        {
            new Color(0.95f, 0.25f, 0.3f),
            new Color(1f, 0.55f, 0.16f),
            new Color(0.28f, 0.5f, 1f),
            new Color(0.2f, 0.85f, 0.95f),
            new Color(0.66f, 0.35f, 1f),
            new Color(0.25f, 0.82f, 0.4f),
            new Color(1f, 0.45f, 0.72f),
            new Color(0.35f, 0.62f, 0.95f),
            new Color(0.1f, 0.75f, 0.55f),
            new Color(0.6f, 0.7f, 0.82f),
        };

        private readonly FacetBoardSelection _selection = new FacetBoardSelection();
        private GUIStyle? _style;

        public bool IsOpen { get; private set; }
        public FacetDefinition FocusedFacet => _selection.Facet;

        public void Open()
        {
            IsOpen = true;
        }

        public void Close()
        {
            IsOpen = false;
        }

        public FacetsBoardCommand ReadInput()
        {
            Mouse? mouse = Mouse.current;
            if (Pressed(Key.Escape) || (mouse != null && mouse.rightButton.wasPressedThisFrame))
            {
                return FacetsBoardCommand.Close;
            }

            if (Pressed(Key.Q))
            {
                _selection.CycleBoard(-1);
            }

            if (Pressed(Key.R))
            {
                _selection.CycleBoard(1);
            }

            int columns = (Pressed(Key.RightArrow) || Pressed(Key.D) ? 1 : 0) - (Pressed(Key.LeftArrow) || Pressed(Key.A) ? 1 : 0);
            int rows = (Pressed(Key.DownArrow) || Pressed(Key.S) ? 1 : 0) - (Pressed(Key.UpArrow) || Pressed(Key.W) ? 1 : 0);
            if (columns != 0)
            {
                _selection.Move(columns, 0);
            }
            else if (rows != 0)
            {
                _selection.Move(0, rows);
            }

            if (Pressed(Key.Enter) || Pressed(Key.NumpadEnter) || Pressed(Key.Space))
            {
                return FacetsBoardCommand.Cut;
            }

            return mouse != null ? ReadMouse(mouse) : FacetsBoardCommand.None;
        }

        private FacetsBoardCommand ReadMouse(Mouse mouse)
        {
            bool clicked = mouse.leftButton.wasPressedThisFrame;
            if (!clicked && mouse.delta.ReadValue().sqrMagnitude <= 0f)
            {
                return FacetsBoardCommand.None;
            }

            Vector2 point = mouse.position.ReadValue();
            point.y = Screen.height - point.y;
            if (clicked)
            {
                for (int i = 0; i < FacetCatalog.Boards.Count; i++)
                {
                    if (ToScreen(TabRect(i)).Contains(point))
                    {
                        _selection.SelectBoard(i);
                        return FacetsBoardCommand.None;
                    }
                }

                if (ToScreen(CutButtonRect).Contains(point))
                {
                    return FacetsBoardCommand.Cut;
                }
            }

            for (int stone = 0; stone < _selection.Board.Stones.Count; stone++)
            {
                foreach (FacetDefinition facet in _selection.Board.Stones[stone].Facets)
                {
                    if (ToScreen(SocketRect(stone, facet.IndexInStone)).Contains(point))
                    {
                        bool wasFocused = ReferenceEquals(facet, _selection.Facet);
                        _selection.Focus(facet);
                        return clicked && wasFocused ? FacetsBoardCommand.Cut : FacetsBoardCommand.None;
                    }
                }
            }

            return FacetsBoardCommand.None;
        }

        public void Draw(GameSimulation simulation)
        {
            _style ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, wordWrap = true };
            VerticalSliceGameController.DrawSolid(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.008f, 0.014f, 0.024f, 0.97f));

            Label(new Rect(40f, 18f, 500f, 36f), $"{VerticalSliceHudPresenter.FormatCount(simulation.CaratBalance)} CARATS TO SPEND", 24, Gold, TextAnchor.MiddleLeft);
            Label(new Rect(550f, 18f, 500f, 36f), $"FACETS  {simulation.Facets.CutCount} / {FacetCatalog.TotalFacetCount}", 24, Ink, TextAnchor.MiddleCenter);
            Label(new Rect(1060f, 18f, 500f, 36f), $"NEXT CARAT IN {VerticalSliceHudPresenter.FormatCount(simulation.GemsUntilNextCarat)} GEMS", 20, Gold, TextAnchor.MiddleRight);

            for (int i = 0; i < FacetCatalog.Boards.Count; i++)
            {
                FacetBoardDefinition board = FacetCatalog.Boards[i];
                bool selected = ReferenceEquals(board, _selection.Board);
                Rect tab = TabRect(i);
                VerticalSliceGameController.DrawPanel(ToScreen(tab), selected ? new Color(0.16f, 0.3f, 0.42f) : new Color(0.03f, 0.05f, 0.08f));
                Label(tab, FacetLabels.Tab(simulation, board), 17, selected ? Ink : Muted, TextAnchor.MiddleCenter);
            }

            for (int stone = 0; stone < _selection.Board.Stones.Count; stone++)
            {
                DrawStone(simulation, stone);
            }

            DrawInspector(simulation);
            Label(
                new Rect(40f, 858f, 1520f, 30f),
                "MOUSE or WASD/ARROWS select  ·  CLICK or ENTER/SPACE cut  ·  Q / R change board  ·  ESC or RIGHT-CLICK close",
                16,
                Muted,
                TextAnchor.MiddleCenter);
        }

        private void DrawStone(GameSimulation simulation, int stoneIndex)
        {
            FacetStoneDefinition stone = _selection.Board.Stones[stoneIndex];
            bool boardLocked = !simulation.IsFacetBoardUnlocked(_selection.Board);
            Color color = boardLocked ? Muted : StoneColors[stoneIndex % StoneColors.Length];
            Rect card = StoneRect(stoneIndex);
            VerticalSliceGameController.DrawSolid(ToScreen(card), new Color(0.022f, 0.035f, 0.055f));
            VerticalSliceGameController.DrawSolid(ToScreen(new Rect(card.x, card.y, card.width, 4f)), color);

            string stoneLock = FacetLabels.StoneLock(simulation, stone);
            Label(new Rect(card.x + 12f, card.y + 8f, 190f, 30f), stone.DisplayName, 18, boardLocked ? Muted : Ink, TextAnchor.MiddleLeft);
            Label(new Rect(card.xMax - 92f, card.y + 8f, 80f, 30f), $"{simulation.Facets.CutsInStone(stone)}/{stone.Facets.Count}", 18, color, TextAnchor.MiddleRight);
            if (stoneLock.Length > 0)
            {
                Label(new Rect(card.x + 12f, card.y + 34f, 266f, 22f), stoneLock, 13, Gold, TextAnchor.MiddleLeft);
            }

            foreach (FacetDefinition facet in stone.Facets)
            {
                DrawSocket(simulation, facet, SocketRect(stoneIndex, facet.IndexInStone), color);
            }
        }

        private void DrawSocket(GameSimulation simulation, FacetDefinition facet, Rect socket, Color color)
        {
            if (ReferenceEquals(facet, _selection.Facet))
            {
                VerticalSliceGameController.DrawSolid(ToScreen(Inset(socket, -4f)), Color.white);
                VerticalSliceGameController.DrawSolid(ToScreen(Inset(socket, -1f)), new Color(0.022f, 0.035f, 0.055f));
            }

            var well = new Color(0.05f, 0.075f, 0.11f);
            Color dim = Color.Lerp(well, color, 0.45f);
            switch (simulation.GetFacetStatus(facet))
            {
                case FacetStatus.Cut:
                    VerticalSliceGameController.DrawSolid(ToScreen(socket), color);
                    VerticalSliceGameController.DrawSolid(ToScreen(new Rect(socket.x + 5f, socket.y + 5f, socket.width - 10f, 5f)), Color.Lerp(color, Color.white, 0.65f));
                    break;
                case FacetStatus.Available:
                    VerticalSliceGameController.DrawSolid(ToScreen(socket), Gold);
                    VerticalSliceGameController.DrawSolid(ToScreen(Inset(socket, 3f)), well);
                    Label(socket, facet.CostCarats.ToString(), 17, Gold, TextAnchor.MiddleCenter);
                    break;
                case FacetStatus.NeedsCarats:
                    VerticalSliceGameController.DrawSolid(ToScreen(socket), dim);
                    VerticalSliceGameController.DrawSolid(ToScreen(Inset(socket, 2f)), well);
                    Label(socket, facet.CostCarats.ToString(), 15, Muted, TextAnchor.MiddleCenter);
                    break;
                case FacetStatus.BoardLocked:
                    VerticalSliceGameController.DrawSolid(ToScreen(new Rect(socket.x + 8f, socket.center.y - 2f, socket.width - 16f, 4f)), dim);
                    break;
                default:
                    VerticalSliceGameController.DrawSolid(ToScreen(Inset(socket, 13f)), dim);
                    break;
            }
        }

        private void DrawInspector(GameSimulation simulation)
        {
            FacetDefinition facet = _selection.Facet;
            FacetStatus status = simulation.GetFacetStatus(facet);
            VerticalSliceGameController.DrawPanel(ToScreen(new Rect(40f, 690f, 1520f, 155f)), new Color(0.025f, 0.045f, 0.07f));
            Label(new Rect(65f, 702f, 1050f, 38f), $"{facet.Stone.DisplayName}  ·  {facet.DisplayName.ToUpperInvariant()}", 25, Ink, TextAnchor.MiddleLeft);
            Label(new Rect(65f, 745f, 1050f, 42f), DescribeEffect(simulation, facet, status), 20, Ink, TextAnchor.MiddleLeft);
            Label(
                new Rect(65f, 793f, 1050f, 32f),
                $"COST {facet.CostCarats} CT  ·  RING {facet.Ring + 1}  ·  STONE {simulation.Facets.CutsInStone(facet.Stone)}/{facet.Stone.Facets.Count}",
                17,
                Muted,
                TextAnchor.MiddleLeft);

            string action = FacetLabels.Action(simulation, facet);
            bool available = status == FacetStatus.Available;
            VerticalSliceGameController.DrawPanel(ToScreen(CutButtonRect), available ? new Color(0.62f, 0.4f, 0.05f) : new Color(0.06f, 0.08f, 0.11f));
            Label(CutButtonRect, action, 20, available ? Color.white : Muted, TextAnchor.MiddleCenter);
        }

        private static string DescribeEffect(GameSimulation simulation, FacetDefinition facet, FacetStatus status)
        {
            FacetEffect effect = facet.Effect;
            string subject = effect.Kind switch
            {
                FacetEffectKind.ToolOutput => $"{EconomyCatalog.GetTool(effect.Tool).DisplayName} gems per {(EconomyCatalog.GetTool(effect.Tool).UseMode == ToolUseMode.Click ? "use" : "second")}",
                FacetEffectKind.AllToolOutput => "Gems taken by every tool",
                FacetEffectKind.ToolRecharge => $"{EconomyCatalog.GetTool(effect.Tool).DisplayName} time between uses",
                FacetEffectKind.BagCapacity => "Bag capacity",
                FacetEffectKind.GemValue => $"{GemCatalog.Get(effect.Gem).DisplayName} sale price",
                FacetEffectKind.AllGemValue => "Sale price of every gem",
                _ => "Carat earning rate",
            };
            string sign = effect.Kind == FacetEffectKind.ToolRecharge ? "-" : "+";
            int current = simulation.Facets.CurrentBasisPoints(effect);
            string note = FacetLabels.IsSoldOut(simulation, effect) ? "  (all of these gems are already sold)" : string.Empty;
            string currentPct = (current / 100m).ToString("0.##", CultureInfo.InvariantCulture);
            string nextPct = ((current + effect.BasisPoints) / 100m).ToString("0.##", CultureInfo.InvariantCulture);
            return status == FacetStatus.Cut
                ? $"{subject}: now {sign}{currentPct}% in total{note}"
                : $"{subject}: {sign}{currentPct}%  →  {sign}{nextPct}%{note}";
        }

        private void Label(Rect rect, string text, int size, Color color, TextAnchor anchor)
        {
            _style!.fontSize = Mathf.Max(9, Mathf.RoundToInt(size * Scale));
            _style.alignment = anchor;
            _style.normal.textColor = color;
            GUI.Label(ToScreen(rect), text, _style);
        }

        private static Rect CutButtonRect => new Rect(1160f, 725f, 370f, 85f);

        private static Rect TabRect(int index) => new Rect(310f + index * 335f, 62f, 310f, 36f);

        private static Rect StoneRect(int index) => new Rect(
            40f + index % FacetBoardSelection.StonesPerRow * 307.5f,
            112f + index / FacetBoardSelection.StonesPerRow * 285f,
            290f,
            272f);

        private static Rect SocketRect(int stone, int socket)
        {
            Rect card = StoneRect(stone);
            return new Rect(
                card.x + 15f + socket % FacetCatalog.FacetsPerRing * 44.5f,
                card.y + 62f + socket / FacetCatalog.FacetsPerRing * 50f,
                38f,
                40f);
        }

        private static Rect Inset(Rect rect, float amount) =>
            new Rect(rect.x + amount, rect.y + amount, rect.width - amount * 2f, rect.height - amount * 2f);

        private static float Scale => Mathf.Min(Screen.width / ReferenceWidth, Screen.height / ReferenceHeight);

        private static Rect ToScreen(Rect rect)
        {
            float scale = Scale;
            return new Rect(
                (Screen.width - ReferenceWidth * scale) * 0.5f + rect.x * scale,
                (Screen.height - ReferenceHeight * scale) * 0.5f + rect.y * scale,
                rect.width * scale,
                rect.height * scale);
        }

        private static bool Pressed(Key key) => VerticalSliceGameController.WasKeyPressed(key);
    }
}
