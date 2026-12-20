using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 大地坠饰（DEEP_026）：「从你的牌库中发现一张随从牌，为你的英雄恢复等同于其法力值消耗的生命值。」
    /// 选项是牌库里的随从（LeagueDiscover.FromDeck），手里打出时挂起等玩家选；回答后把选中的原实体抽上来，
    /// 再按它抽上来之后的费用给英雄回血。牌库里没有随从就不开选择，也不回血。
    /// </summary>
    internal static class PendantOfEarth
    {
        internal const int DbfId = 102426;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 c2637f62e4cd）。
        [LeagueCard("DEEP_026", 102426, Version = "c2637f62e4cd")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                PowerTask = new DecisionSpellTask("league/deep-026/v1",
                    LeagueDiscover.FromDeck(p => p is Minion),
                    new CustomTask((g, c, s, t, stack) => {
                        var drawn = LeagueDiscover.DrawChosen(g, c, stack);
                        if (drawn != null) new HealTask(drawn.Cost, EntityType.HERO).Process(g, c, s, t, stack);
                    }))
            };
        }
    }
}
