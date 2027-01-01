using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class WingCommanderMulverick
    {

        // 空袭（AV_293e，dbf 71349，穆维里克的附魔）：卡表文本「荣誉消灭：召唤一只 2/2 并具有突袭的双足飞龙。」
        // 定义行自带 HONORABLE_KILL=1（1920）。它只做标签：光环把标签按次挂到友方随从上；真正授予的任务在
        // 穆维里克的卡上声明（DeclareGrant），结算处问 TaskOf。行里的 791（突袭）不进附魔——那是卡表行的杂项标签，
        // 附魔的 Enchant 以这里声明的为准。
        [LeagueCard("AV_293e", 71349, Version = "e0ef5c974636")]
        internal static void ConfigureGrant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Enchant = new Enchant(new Effect(GameTag.HONORABLE_KILL, EffectOperator.SET, 1)),
            };
        }
    }
}
