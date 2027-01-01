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
        [LeagueCard("BE_017",DbfId, StandardModule = true, Version = "3b097f7e2e9f")]
        internal static void Configure(Card card) {
            _ = Abilities;
 card.Implemented = true; card.ConsumesHistory = true;
            ActivatableRules.Declare(card);   // ACTIVATABLE_MINION：对手回合被召唤进场也即醒（Actions/ActivatableRules 的证据注）
            card.Power = new Power { Aura = new AdaptiveCostEffect(s => OldGodRules.DeathrattleSummons(s.Controller)) };
        }
    }
}
