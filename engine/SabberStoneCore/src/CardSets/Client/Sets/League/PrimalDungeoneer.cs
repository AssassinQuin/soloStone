using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 原初地下城历险家（WC_005）：「战吼：抽一张法术牌。如果是自然法术牌，则再抽一张元素牌。」
    /// 两段都走 LeagueDraw.First（牌库从前往后找第一张符合的）；法术派系看 SPELL_SCHOOL 标签
    /// （自然 = 4，hearthstone 包的 SpellSchool.NATURE），元素看卡牌种族。
    /// </summary>
    internal static class PrimalDungeoneer
    {
        internal const int DbfId = 63331;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 29fdab0be643）。
        [LeagueCard("WC_005", 63331, Version = "29fdab0be643")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                var spell = LeagueDraw.First(c, p => p.Card.Type == CardType.SPELL);
                if (spell == null || spell.Card[GameTag.SPELL_SCHOOL] != LeagueSpellSchool.Nature) return;
                LeagueDraw.First(c, p => p.Card.IsRace(Race.ELEMENTAL));
            }) };
        }
    }
}
