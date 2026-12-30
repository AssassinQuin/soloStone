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
    internal static class TarSlick
    {
        internal const int DbfId = 97736;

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

        /// <summary>登记焦油飞溅的附魔定义及其回合期限。</summary>
        [LeagueCard("TTN_726e", 97734, Version = "d55ba8cb3ba5")]
        internal static void ConfigureOily(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
        }
    }
}
