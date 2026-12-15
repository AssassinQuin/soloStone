using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 奥（BT_735，dbf 57195）：5 费 7/3 的中立传说随从，野兽/元素双种族。卡表文本「亡语：召唤一个0/3的可以在你的下个回合
    /// 复活本随从的「奥的灰烬」。」
    /// 规则出处（Hearthstone Wiki 的 Al'ar 页，2026-12-14 下载原页读过）：卡面「Deathrattle: Summon a 0/3 Ashes of Al'ar that
    /// resurrects this minion on your next turn.」；补丁记录里卡面的最后一条改动是「Patch 25.0.0.158725 (2022-11-29):
    /// Minion types are now Beast / Elemental (previously: Elemental).」；页面没有备注一节。双种族由生成器写进定义行。
    /// 奥的灰烬（BT_735t，1 费 0/3）的卡面是「At the start of your turn, transform this into Al'ar.」——回合开始时变身成奥
    /// （EffectContext.Transform，全新实体、满状态），变身后它就是奥了，触发不再有意义。亡语召唤落在它死掉的位置
    /// （SummonSide.DEATHRATTLE）；本体活着、场满时被触发就不召唤（外面包一层条件，不挡后面的任务）。
    /// </summary>
    internal static class Alar
    {
        internal const int DbfId = 57195;
        internal const string Token = "BT_735t";

        [LeagueCard("BT_735", DbfId, Version = "24110fb9b141")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                DeathrattleTask = ComplexTask.Conditional(
                    new SelfCondition(p => p.Controller != null && !p.Controller.BoardZone.IsFull),
                    new SummonTask(Token, 1, SummonSide.DEATHRATTLE))
            };
        }

        // 奥的灰烬（BT_735t，dbf 57982）：1 费 0/3。「At the start of your turn, transform this into Al'ar.」
        // TURN_START 默认只在它自己的回合开始发（引擎的 Validate）。
        [LeagueCard(Token, 57982, Version = "f9682cd83eeb")]
        internal static void ConfigureToken(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = new CustomTask((game, controller, source, target, stack) =>
                        new EffectContext(game, controller.Id, source.Id, target?.Id, stack).Transform(source.Id, "BT_735"))
                }
            };
        }
    }
}
