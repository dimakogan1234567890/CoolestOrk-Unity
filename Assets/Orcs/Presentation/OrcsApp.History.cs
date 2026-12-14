using System.Linq;
using CoolestOrc.Core;
using UnityEngine.UIElements;

namespace CoolestOrc.Presentation
{
    public sealed partial class OrcsApp
    {
        private string TurnHeading(TurnRecord turn)
        {
            string cardName = turn.Card.Kind == CardKind.Superweapon ? UiText.T("супероружие", "superweapon")
                : turn.Card.Kind == CardKind.Twins ? UiText.T("близнецы", "twins") : UiText.T("орк", "orc");
            return turn.Number + ". " + session.View.Players[turn.PlayerId].Name + ": " + cardName
                + UiText.T(" → территория ", " → territory ") + (turn.TerritoryId + 1);
        }

        private void ShowHistory()
        {
            if (session == null) { ShowMenu(); return; }
            CancelCardGesture(); selected = null; screen = "history"; NewPage();
            Header(UiText.T("Ходы партии", "Match moves"));
            var scroll = new ScrollView(); scroll.AddToClassList("history-scroll"); page.Add(scroll);
            var turns = session.TurnHistory;
            if (turns.Count == 0) Label(scroll, UiText.T("Первый ход ещё не сделан", "No moves played yet"), "heading");
            // Newest first: no auto-scrolling, and viewing never advances the match.
            for (int i = turns.Count - 1; i >= 0; i--)
            {
                TurnRecord turn = turns[i]; var row = Element(scroll, "history-row");
                var art = Element(row, "history-card");
                CardVisual(art, turn.Card, turn.Side, false, true, false);
                var text = Element(row, "history-text");
                var heading = Label(text, TurnHeading(turn), "player-name"); heading.style.color = PlayerColors[turn.PlayerId];
                Label(text, UiText.Traits(turn.Card.Kind == CardKind.Superweapon ? turn.Card.Weapon : turn.Card.TraitsForSide(turn.Side)), "history-detail");
                if (turn.Card.Kind == CardKind.Twins)
                    Label(text, UiText.T("Сторона ", "Side ") + turn.Side, "history-detail");
                if (turn.Card.Kind == CardKind.Superweapon)
                    Label(text, turn.RepeatedWeapon
                        ? UiText.T("Повторное оружие: признак уже выключен, карта и ход потрачены.", "Repeated weapon: the trait was already disabled; the card and turn were spent.")
                        : UiText.T("Признак выключен для всех орков этой территории.", "The trait is disabled for all orcs on this territory."), "history-detail");
                if (turn.ClosedTerritory)
                    Label(text, UiText.T("Территория закрыта. +1 очко: ", "Territory closed. +1 point: ")
                        + string.Join(", ", turn.TerritoryWinners.Select(p => session.View.Players[p].Name).ToArray()), "history-detail");
                if (turn.NewlyWaitingPlayers.Count > 0)
                    Label(text, UiText.T("Ходы закончились: ", "No moves remaining: ")
                        + string.Join(", ", turn.NewlyWaitingPlayers.Select(p => session.View.Players[p].Name).ToArray()), "history-detail");
                if (turn.FinishedMatch) Label(text, UiText.T("Партия завершена", "Match finished"), "history-detail");
            }
            Footer(ShowBoard);
        }
    }
}
