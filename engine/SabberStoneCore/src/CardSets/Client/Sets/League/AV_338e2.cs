using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Triggers;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class HoldTheBridge
    {

        // 士气高涨（AV_338e2，dbf 74888）：卡表文本「<b>吸血</b> this turn.」，卡表行带 TAG_ONE_TURN_EFFECT。
        // 坚守桥梁的「直到回合结束」的吸血，回合结束整个附魔被撤走，吸血随之消失。
        [LeagueCard("AV_338e2", 74888, Version = "a2812f6692ca")]
        internal static void ConfigureLifestealEnchant(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;   // 卡表行自带（mechanics 里），这里点亮一次不依赖行
            // 引擎惯例（WW_815e 的注）：TAG_ONE_TURN_EFFECT 之外再挂自己的回合结束触发兜底，保证附魔
            // 在回合结束撤掉（只撤施法者自己的回合结束——「直到回合结束」是施法者的回合）。
            card.Power = new Power {
                Enchant = new Enchant(new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1)),
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task } };
        }
    }
}
