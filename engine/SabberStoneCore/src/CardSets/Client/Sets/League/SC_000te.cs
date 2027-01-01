using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SpawningPool
    {

        // 虫族速推（SC_000te，dbf 112803，孵化池的附魔）：卡表文本「Your Zerg minions have Rush this turn.」
        [LeagueCard("SC_000te", 112803, Version = "b99216b276a9")]
        internal static void ConfigureRush(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Aura = new Aura(AuraType.BOARD, new Effect(GameTag.RUSH, EffectOperator.SET, 1)) {
                Condition = new SelfCondition(p => FamilyRules.Is(p, CardFamily.Zerg)) } };
        }
    }
}
