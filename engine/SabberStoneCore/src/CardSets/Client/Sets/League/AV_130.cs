using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 军团士兵（AV_130，dbf 70232）：6 费 9/3 的中立普通随从。卡表文本「亡语：使你手牌中的所有随从牌获得+2/+2。」
    /// 规则出处（Hearthstone Wiki 的 Legionnaire 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Give all minions in your
    /// hand +2/+2.」；补丁记录里没有卡面改动；页面没有备注一节。
    /// 手里的每张随从牌各挂一次行军令（AV_130e，+2/+2 的数值附魔）；手里没有随从就什么都不发生。
    /// </summary>
    internal static class Legionnaire
    {
        internal const int DbfId = 70232;

        [LeagueCard("AV_130", DbfId, Version = "13922553d768")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    foreach (IPlayable handCard in controller.HandZone.Where(p => p is Minion).ToArray())
                        Generic.AddEnchantmentBlock(game, Cards.FromId("AV_130e"), (IPlayable)source, handCard);
                })
            };
        }

        // 行军令（AV_130e，dbf 70233）：「+2/+2。」数值附魔。
        [LeagueCard("AV_130e", 70233, Version = "1be41a1d34a4")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
        }
    }
}
