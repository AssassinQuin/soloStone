using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 暗中生长（LEG_CS3_028）：「从你的牌库中发现一张法术牌。」选项是牌库里的法术（LeagueDiscover.FromDeck），
    /// 手里打出时挂起等玩家选；回答后把选中的原实体抽上来。牌库里没有法术就不开选择，什么也不发生。
    /// </summary>
    internal static class ThriveInTheShadows
    {
        internal const int DbfId = 130585;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d77ab7550e89）。
        [LeagueCard("LEG_CS3_028", 130585, Version = "d77ab7550e89")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DecisionSpellTask("league/leg-cs3-028/v1",
                    LeagueDiscover.FromDeck(p => p is Spell),
                    new CustomTask((g, c, s, t, stack) => LeagueDiscover.DrawChosen(g, c, stack)))
            };
        }
    }
}
