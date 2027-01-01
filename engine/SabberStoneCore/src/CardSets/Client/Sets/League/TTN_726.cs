// 焦油飞溅（TTN_726）：先叠加本回合随从受伤倍率，再结算目标伤害。
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class TarSlick
    {

        /// <summary>登记焦油飞溅的目标要求与结算顺序。</summary>
        [LeagueCard("TTN_726", 97736, Version = "396dc474b299")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                new CustomTask((game, controller, source, target, stack) => CombatRules.DoubleMinionDamageThisTurn(game)),
                new DamageTask(1, EntityType.TARGET, true)) };
        }
    }
}
