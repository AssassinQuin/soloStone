// 恩佐斯，梦境之末（BE_017）的四个技能与衍生物：召唤/大军/领域/操纵挂在 OldGodRules.Recipe，落位与掩码走古神规则；
// 卡文件只声明 Power 与技能池（挂钩点 [StandardCard]，注册见 LeagueCardAttribute 反射）。
using SabberStoneCore.Identity;
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class NzothDreamsEnd
    {
        [LeagueCard("BE_017t6e",135608, StandardModule = true)]
        internal static void Domain(Card card) {
            Token(card);
            card.Power = new Power { Enchant = new Enchant(GameTag.DEATHRATTLE,EffectOperator.SET,1),
                DeathrattleTask = new DamageTask(2,EntityType.OP_MINIONS) };
        }
    }
}
