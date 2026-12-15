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
    /// 娃娃机（DMF_069，dbf 61626）：6 费 6/3 的中立普通机械随从。卡表文本「突袭。亡语：抽一张随从牌并使其获得+3/+3。」
    /// 规则出处（Hearthstone Wiki 的 Claw Machine 页，2026-12-14 下载原页读过）：卡面「Rush. Deathrattle: Draw a minion and
    /// give it +3/+3.」；补丁记录里没有卡面改动；页面没有备注一节。突袭和野兽在定义标签里。
    /// 按「抽一张随从牌」从牌库抽（EffectContext.DrawWhere，只抽符合条件的，没有符合的不抽、不吃疲劳）；抽到的挂
    /// 哇！（DMF_069e，+3/+3）。抽到的是随从牌本身（手里的它保持+3/+3，再打出也是加过的）。
    /// </summary>
    internal static class ClawMachine
    {
        internal const int DbfId = 61626;

        [LeagueCard("DMF_069", DbfId, Version = "c1a64b86f1a3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                    IPlayable drawn = context.DrawWhere(p => p is Minion);
                    if (drawn != null)
                        Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_069e"), (IPlayable)source, drawn);
                })
            };
        }

        // 哇！（DMF_069e，dbf 62045）：「+3/+3。」数值附魔。
        [LeagueCard("DMF_069e", 62045, Version = "9dc95e6a5e0e")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)) };
        }
    }
}
