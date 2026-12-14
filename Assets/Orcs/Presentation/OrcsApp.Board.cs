using System;
using System.Collections.Generic;
using System.Linq;
using CoolestOrc.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace CoolestOrc.Presentation
{
    public sealed partial class OrcsApp
    {
        private static readonly Color[] PlayerColors = {
            new Color32(111, 194, 219, 255), new Color32(235, 171, 105, 255),
            new Color32(183, 150, 223, 255), new Color32(150, 204, 121, 255)
        };
        private readonly Dictionary<int, int> previewSides = new Dictionary<int, int>();
        private Card dragCard;
        private Vector2 dragStart;
        private int dragPointer = -1;
        private bool dragging;
        private VisualElement dragGhost;

        private void ShowBoard()
        {
            if (session == null) { ShowMenu(); return; }
            if (session.View.Finished) { ShowResults(); return; }
            if (screen != "board") botAt = Time.unscaledTime + 1f;
            screen = "board"; NewPage(); var view = session.View; var active = view.Players[view.ActivePlayerId];
            Header(UiText.T("Ход: ", "Turn: ") + active.Name + "   ·   " + UiText.T("Колода ", "Deck ") + view.DeckCount);
            if (selected == null)
            {
                var opponents = Element(page, "opponent-hands");
                foreach (var player in view.Players)
                {
                    if (player.Id == active.Id) continue;
                    int playerId = player.Id;
                    var strip = Element(opponents, "opponent-hand");
                    strip.style.borderLeftColor = PlayerColors[playerId];
                    Label(strip, player.Name + "  ·  " + player.Score, "player-name");
                    var mini = Element(strip, "mini-hand");
                    foreach (Card card in player.Hand) MiniCard(mini, card, PreviewSide(card));
                    if (player.WaitingForEnd) { strip.AddToClassList("waiting"); Label(strip, UiText.T("Все возможные ходы закончились", "No moves remaining"), "tiny"); }
                    strip.RegisterCallback<ClickEvent>(e => ShowHand(playerId));
                }
            }
            var playArea = Element(page, "play-area");
            if (selected != null)
            {
                var preview = Element(playArea, "selected-card");
                Label(preview, UiText.T("Выберите территорию", "Choose a territory"), "heading");
                CardVisual(preview, selected, selectedSide, true, false);
                Button(preview, UiText.T("Отмена", "Cancel"), () => { selected = null; ShowBoard(); }, "small-button");
            }
            var grid = Element(playArea, "territories");
            for (int t = 0; t < 5; t++) TerritoryTile(grid, view.Territories[t]);
            if (selected == null)
            {
                var hand = Element(page, "active-hand");
                var name = Element(hand, "hand-name"); name.style.borderLeftColor = PlayerColors[active.Id];
                Label(name, active.Name, "player-name"); Label(name, UiText.T("Очки: ", "Points: ") + active.Score, "tiny");
                name.RegisterCallback<ClickEvent>(e => ShowHand(active.Id));
                foreach (Card card in active.Hand) CardVisual(hand, card, PreviewSide(card), HumanTurn, true);
            }
            var bottom = Element(page, "footer"); Button(bottom, UiText.T("‹ Назад", "‹ Back"), ShowMenu, "small-button");
            Button(bottom, UiText.T("Ходы", "Moves"), ShowHistory, "small-button");
            if (useBots && view.Players[0].WaitingForEnd)
                Label(bottom, UiText.T("У вас закончились все возможные ходы", "You have no moves remaining"), "waiting-message");
            else if (session.LastTurn != null)
                Label(bottom, TurnHeading(session.LastTurn), "last-turn");
        }

        private void TerritoryTile(VisualElement parent, TerritoryView territory)
        {
            var tile = Element(parent, "territory"); tile.userData = territory.Id;
            tile.style.width = Length.Percent(territory.Id < 3 ? 32.5f : 49f);
            tile.EnableInClassList("closed", territory.IsClosed);
            tile.EnableInClassList("last-played", selected == null && session.LastTurn != null && session.LastTurn.TerritoryId == territory.Id);
            if (selected != null)
                tile.EnableInClassList("legal-target", session.CanPlay(session.View.ActivePlayerId, selected.Id, territory.Id, selected.Kind == CardKind.Superweapon ? 0 : selectedSide) == MoveError.None);
            Label(tile, UiText.T("ТЕРРИТОРИЯ ", "TERRITORY ") + (territory.Id + 1) + (territory.IsClosed ? UiText.T(" · закрыта", " · closed") : ""), "tile-title");
            foreach (FormationView formation in territory.RankedFormations())
            {
                var line = Element(tile, "formation-mini");
                var badge = Label(line, (formation.PlayerId + 1).ToString(), "player-badge"); badge.style.color = PlayerColors[formation.PlayerId];
                var cards = Element(line, "placed-mini");
                foreach (PlacedOrc card in formation.Cards) MiniCard(cards, card.Card, card.Side);
                for (int empty = formation.Cards.Count; empty < 4; empty++) Label(cards, "·", "empty-slot");
                CombinationTable(line, formation.Profile, territory.Disabled, true);
            }
            tile.RegisterCallback<ClickEvent>(e => { if (selected == null) ShowTerritory(territory.Id); else TryTarget(territory.Id); });
        }

        private void CombinationTable(VisualElement parent, CombinationProfile profile, Trait disabled, bool compact)
        {
            var table = Element(parent, compact ? "combo-table-mini" : "combo-table");
            for (int rank = 0; rank < 5; rank++)
            {
                bool off = (disabled & (Trait)(1 << rank)) != 0;
                var cell = Element(table, "combo-cell"); cell.EnableInClassList("disabled-trait", off);
                cell.Add(new TraitIcon(rank));
                if (!compact) Label(cell, UiText.TraitName(rank), "tiny");
                Label(cell, off ? UiText.T("выкл.", "off") : UiText.Combo(profile.Counts[rank]), "combo-value");
            }
        }

        private VisualElement MiniCard(VisualElement parent, Card card, int side)
        {
            var mini = Element(parent, "mini-card"); mini.pickingMode = PickingMode.Ignore;
            if (card.Kind == CardKind.Twins) mini.AddToClassList("twins");
            if (card.Kind == CardKind.Superweapon) mini.AddToClassList("weapon");
            Trait mask = card.Kind == CardKind.Superweapon ? card.Weapon : card.TraitsForSide(side);
            for (int rank = 0; rank < 5; rank++)
            {
                var mark = Element(mini, "trait-mark"); mark.pickingMode = PickingMode.Ignore;
                mark.EnableInClassList("trait-present", (mask & (Trait)(1 << rank)) != 0);
            }
            mini.tooltip = UiText.Traits(mask); return mini;
        }

        private int PreviewSide(Card card)
        { int side; return card.Kind == CardKind.Twins && previewSides.TryGetValue(card.Id, out side) ? side : 1; }

        private VisualElement CardVisual(VisualElement parent, Card card, int side, bool playable, bool compact, bool allowFlip = true)
        {
            var visual = Element(parent, "card");
            if (compact) visual.AddToClassList("compact-card");
            visual.EnableInClassList("twins", card.Kind == CardKind.Twins); visual.EnableInClassList("weapon", card.Kind == CardKind.Superweapon);
            string title = card.Kind == CardKind.Superweapon ? UiText.T("СУПЕРОРУЖИЕ", "SUPERWEAPON") : card.Kind == CardKind.Twins ? UiText.T("БЛИЗНЕЦЫ", "TWINS") : UiText.T("ОРК ", "ORC ") + (card.Id + 1);
            Label(visual, title, "card-title");
            var body = Element(visual, "card-body");
            if (card.Kind != CardKind.Superweapon) body.Add(new OrcPortrait(card.Id));
            var traits = Element(body, "card-traits");
            Trait mask = card.Kind == CardKind.Superweapon ? card.Weapon : card.TraitsForSide(side);
            for (int r = 4; r >= 0; r--)
            {
                if ((mask & (Trait)(1 << r)) == 0) continue;
                var row = Element(traits, "trait-row"); row.Add(new TraitIcon(r)); if (!compact) Label(row, UiText.TraitName(r), "tiny");
            }
            if (card.Kind == CardKind.Twins && allowFlip)
                Button(visual, UiText.T("Перевернуть", "Flip"), () => {
                    previewSides[card.Id] = side == 1 ? 2 : 1;
                    if (selected != null && selected.Id == card.Id) selectedSide = previewSides[card.Id]; RenderCurrent();
                }, "flip-button");
            if (playable)
            {
                visual.AddToClassList("playable-card");
                visual.RegisterCallback<PointerDownEvent>(e => BeginCardGesture(e, card));
            }
            return visual;
        }

        private void ShowHand(int playerId)
        {
            screen = "hand"; focusPlayer = playerId; selected = null; NewPage(); var player = session.View.Players[playerId];
            Header(UiText.T("Рука: ", "Hand: ") + player.Name);
            var row = Element(page, "detail-body");
            Button(row, "‹", () => ShowHand((playerId + session.View.Players.Count - 1) % session.View.Players.Count), "arrow-button");
            var cards = Element(row, "large-hand");
            foreach (Card card in player.Hand) CardVisual(cards, card, PreviewSide(card), HumanTurn && playerId == session.View.ActivePlayerId, false);
            Button(row, "›", () => ShowHand((playerId + 1) % session.View.Players.Count), "arrow-button");
            if (player.WaitingForEnd)
            {
                cards.AddToClassList("waiting"); Label(page, playerId == 0 && useBots ? UiText.T("У вас закончились все возможные ходы", "You have no moves remaining") : UiText.T("У игрока закончились все возможные ходы", "This player has no moves remaining"), "waiting-message");
            }
            Footer(ShowBoard);
        }

        private void ShowTerritory(int territoryId)
        {
            screen = "territory"; focusTerritory = territoryId; selected = null; NewPage(); var t = session.View.Territories[territoryId];
            Header(UiText.T("Территория ", "Territory ") + (territoryId + 1) + (t.IsClosed ? UiText.T(" · закрыта", " · closed") : ""));
            var body = Element(page, "detail-body");
            Button(body, "‹", () => ShowTerritory((territoryId + 4) % 5), "arrow-button");
            var list = new ScrollView(); list.AddToClassList("territory-detail"); body.Add(list);
            foreach (var f in t.RankedFormations())
            {
                var row = Element(list, "detail-formation");
                var name = Label(row, session.View.Players[f.PlayerId].Name + (t.Winners.Contains(f.PlayerId) ? " +1" : ""), "detail-player"); name.style.color = PlayerColors[f.PlayerId];
                var cards = Element(row, "spent-cards");
                foreach (var c in f.Cards) CardVisual(cards, c.Card, c.Side, false, true, false);
                for (int empty = f.Cards.Count; empty < 4; empty++) Label(cards, "—", "empty-card");
                CombinationTable(row, f.Profile, t.Disabled, false);
            }
            Button(body, "›", () => ShowTerritory((territoryId + 1) % 5), "arrow-button"); Footer(ShowBoard);
        }

        private void SelectCard(Card card)
        { if (!HumanTurn) return; selected = card; selectedSide = PreviewSide(card); ShowBoard(); }

        private void TryTarget(int territoryId)
        {
            if (selected == null || !HumanTurn) return;
            Card card = selected; int side = card.Kind == CardKind.Superweapon ? 0 : selectedSide;
            MoveError error = session.CanPlay(session.View.ActivePlayerId, card.Id, territoryId, side);
            if (error != MoveError.None) { ShowError(error); return; }
            if (card.Kind == CardKind.Twins)
            {
                var box = Dialog(UiText.T("Какой стороной применяем?", "Which side will you play?"), "");
                Button(box, UiText.Traits(card.Front), () => Commit(card, territoryId, 1));
                Button(box, UiText.Traits(card.Back), () => Commit(card, territoryId, 2));
                Button(box, UiText.T("Отмена", "Cancel"), CloseDialog, "small-button"); return;
            }
            if (card.Kind == CardKind.Superweapon && (session.View.Territories[territoryId].Disabled & card.Weapon) != 0)
            {
                var box = Dialog(UiText.T("Повторное супероружие", "Repeated superweapon"), UiText.T("Этот признак уже выключен. Применить ещё одно оружие и потратить ход?", "This trait is already disabled. Play another weapon and use this turn?"));
                Button(box, UiText.T("Применить", "Play"), () => Commit(card, territoryId, 0)); Button(box, UiText.T("Отмена", "Cancel"), CloseDialog, "small-button"); return;
            }
            Commit(card, territoryId, side);
        }
        private void Commit(Card card, int territoryId, int side)
        {
            CloseDialog(); var v = session.View;
            var result = session.Submit(new PlayCardCommand(Guid.NewGuid().ToString("N"), v.Version, v.ActivePlayerId, card.Id, territoryId, side));
            if (!result.Success) ShowError(result.Error);
        }

        private void ShowResults()
        {
            screen = "results"; selected = null; NewPage(); Header(UiText.T("Итоги партии", "Match results"));
            var center = Element(page, "center"); var v = session.View;
            Label(center, v.Winners.Count > 1 ? UiText.T("ОБЩАЯ ПОБЕДА", "SHARED VICTORY") : UiText.T("ПОБЕДИТЕЛЬ", "WINNER"), "heading");
            Label(center, string.Join(" · ", v.Winners.Select(id => v.Players[id].Name).ToArray()), "heading");
            foreach (var p in v.Players.OrderByDescending(p => p.Score)) Label(center, p.Name + "   " + p.Score, "result-score");
            Button(center, UiText.T("Ходы партии", "Match moves"), ShowHistory);
            Button(center, UiText.T("В главное меню", "Main menu"), ShowMenu);
        }

        private void BeginCardGesture(PointerDownEvent e, Card card)
        {
            if (!HumanTurn || overlay != null || dragPointer >= 0 || e.button != 0) return;
            var target = e.target as VisualElement;
            if (target is Button || (target != null && target.GetFirstAncestorOfType<Button>() != null)) return;
            dragCard = card; dragStart = new Vector2(e.position.x, e.position.y); dragPointer = e.pointerId; dragging = false;
            root.CapturePointer(e.pointerId); e.StopPropagation();
        }
        private void DragMove(PointerMoveEvent e)
        {
            if (dragPointer != e.pointerId || dragCard == null) return;
            Vector2 point = new Vector2(e.position.x, e.position.y);
            if (!dragging && Vector2.Distance(point, dragStart) > 12)
            {
                dragging = true; SelectCard(dragCard);
                dragGhost = Label(root, UiText.T("Карта", "Card"), "drag-ghost"); dragGhost.pickingMode = PickingMode.Ignore;
            }
            if (dragGhost != null) { dragGhost.style.left = point.x - 25; dragGhost.style.top = point.y - 35; }
        }
        private void DragEnd(PointerUpEvent e)
        {
            if (dragPointer != e.pointerId || dragCard == null) return;
            Card card = dragCard; bool wasDragging = dragging;
            var target = root.panel.Pick(new Vector2(e.position.x, e.position.y)); int territoryId = -1;
            while (target != null) { if (target.userData is int) { territoryId = (int)target.userData; break; } target = target.parent; }
            ResetGesture(); root.ReleasePointer(e.pointerId); e.StopPropagation();
            if (!wasDragging) SelectCard(card); else if (territoryId >= 0) TryTarget(territoryId);
        }
        private void ResetGesture()
        {
            dragPointer = -1; dragCard = null; dragging = false;
            if (dragGhost != null) dragGhost.RemoveFromHierarchy(); dragGhost = null;
        }
        private void CancelCardGesture()
        {
            int pointer = dragPointer; ResetGesture();
            if (root != null && pointer >= 0) root.ReleasePointer(pointer);
        }
    }
}
