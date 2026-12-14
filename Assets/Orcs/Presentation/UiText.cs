using System.Collections.Generic;
using CoolestOrc.Core;

namespace CoolestOrc.Presentation
{
    internal static class UiText
    {
        internal static bool English;
        internal static string T(string ru, string en) { return English ? en : ru; }
        internal static string TraitName(int rank)
        {
            string[] ru = { "Точилы", "Швырялы", "Рубилы", "Крушилы", "АААААА" };
            string[] en = { "Claws", "Throwers", "Slashers", "Crushers", "AAAAAA" };
            return (English ? en : ru)[rank];
        }
        internal static string TraitShort(int rank)
        { return TraitName(rank).Substring(0, rank == 4 ? 2 : 3); }
        internal static string Traits(Trait traits)
        {
            var names = new List<string>();
            for (int i = 0; i < 5; i++) if ((traits & (Trait)(1 << i)) != 0) names.Add(TraitName(i));
            return string.Join(" · ", names.ToArray());
        }
        internal static string Combo(int count)
        {
            string[] ru = { "—", "1", "пара", "тройка", "каре" };
            string[] en = { "—", "1", "pair", "triple", "four" };
            return (English ? en : ru)[count];
        }
        internal static string Error(MoveError error)
        {
            switch (error)
            {
                case MoveError.TerritoryFull: return T("Вы заполнили всю территорию и больше не можете добавлять сюда орков.", "Your four spaces on this territory are full. You cannot add more orcs here.");
                case MoveError.TerritoryClosed: return T("Территория уже закрыта.", "This territory is already closed.");
                case MoveError.WrongPlayer: return T("Сейчас ход другого игрока.", "It is another player's turn.");
                case MoveError.StaleVersion: return T("Поле уже изменилось. Выберите карту ещё раз.", "The board has changed. Select a card again.");
                case MoveError.InvalidSide: return T("Выберите сторону близнецов.", "Choose which side of the twins to play.");
                case MoveError.MatchFinished: return T("Партия завершена.", "The match has ended.");
                default: return T("Этот ход недоступен. Выберите другую карту или территорию.", "That move is unavailable. Select another card or territory.");
            }
        }
        internal static string Rules()
        {
            return T(
                "ЦЕЛЬ\nПолучите больше всего очков на пяти территориях. При равных максимальных очках побеждают все лидеры.\n\nХОД\nВсе руки открыты. В начале хода вы добираете до шести карт и разыгрываете одну. Если ход возможен, его нужно сделать.\n\nОРКИ\nУ каждого игрока четыре места на каждой территории. Нажмите на свою карту, затем на территорию. Близнецов можно перевернуть; выбранная сторона фиксируется при выкладке.\n\nКОМБИНАЦИИ\nСначала сравниваются каре, затем тройки, пары и одиночные признаки. Внутри уровня сначала сравнивается число комбинаций, затем сила их признаков. От младшего к старшему: Точилы, Швырялы, Рубилы, Крушилы, АААААА.\n\nСУПЕРОРУЖИЕ\nВыключает свой признак у всех орков на выбранной открытой территории, включая будущие карты. Повторное оружие разрешено. Его можно применять даже после выкладки всех двадцати орков.\n\nТЕРРИТОРИЯ И ОЧКИ\nКогда каждый выложил четыре орка, территория закрывается. Только игроки с максимальным полным профилем получают по одному очку.\n\nНЕТ ХОДОВ\nЕсли после добора играть больше нечем, игрок ждёт окончания с шестью картами. Новых карт он не берёт, но по-прежнему может получить очки. Партия заканчивается после закрытия пяти территорий.",
                "GOAL\nScore the most points across five territories. All players tied for the highest score win together.\n\nTURN\nAll hands are visible. Draw up to six cards at the start of your turn, then play one. A legal move is mandatory.\n\nORCS\nEach player has four spaces in each territory. Tap your card, then a territory. Twins have two sides; the side you play stays fixed.\n\nCOMBINATIONS\nCompare fours, triples, pairs, then single traits. In each group compare the number of combinations first, then their trait ranks. Weak to strong: Claws, Throwers, Slashers, Crushers, AAAAAA.\n\nSUPERWEAPONS\nDisable one trait for every orc in an open territory, including future cards. Repeated weapons are allowed, even after you have placed all twenty orcs.\n\nTERRITORY SCORING\nA territory closes once every player has placed four orcs. Each player tied for the strongest complete profile scores one point.\n\nNO MOVES\nA player with no possible action waits with six cards, draws no more cards and remains eligible for points. The match ends when all five territories are closed.");
        }
    }
}
