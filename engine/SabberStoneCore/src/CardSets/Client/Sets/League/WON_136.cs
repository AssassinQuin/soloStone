using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 艾雅·黑掌（WON_136，dbf 102681）：6 费 6/3 的中立传说随从。卡表文本「战吼，亡语：召唤一个青玉魔像。」
    /// 规则出处（Hearthstone Wiki 的 Aya Blackpaw 页，2026-12-14 下载原页读过）：卡面「Battlecry and Deathrattle: Summon a
    /// Jade Golem.」；补丁记录里没有卡面改动；页面没有备注一节（Notes 指向 Jade Golem 页：第一只 1/1，之后每只 +1/+1，
    /// 按玩家计数——机制在 Actions/JadeRules.cs，出处写在那里）。
    /// 战吼按默认位置召唤下一只青玉魔像（JadeRules，衍生牌 CFM_712_t01 的定义在引擎自带的卡牌文件里，数值一致，
    /// 数值在入场前写进实体标签）；亡语落在它死掉的位置（SummonSide.DEATHRATTLE 的写法和这次补池的其余亡语一致）。
    /// </summary>
    internal static class AyaBlackpaw
    {
        internal const int DbfId = 102681;
        internal const string Golem = "CFM_712_t01";

        [LeagueCard("WON_136", DbfId, Version = "1dfbeb804573")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                PowerTask = new CustomTask((game, controller, source, target, stack) =>
                    JadeRules.SummonJadeGolem(controller, source, Golem)),
                DeathrattleTask = new CustomTask((game, controller, source, target, stack) =>
                    JadeRules.SummonJadeGolem(controller, source, Golem, EffectContext.DeathrattlePosition(controller, source)))
            };
        }
    }
}
