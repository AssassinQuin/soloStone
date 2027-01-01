using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AmanThul
    {

        // 扫出历史。第一个目标随技能提交，剩余敌方随从逐个按实体列出，同名随从也可分别选择。
        [LeagueCard("TTN_429t2", 97106, Version = "c4977398b362")]
        internal static void ConfigureStrike(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_ENEMY_TARGET] = 0 });
            card.TargetingAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.Interactable.Any();
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (t is not Minion first || first.Zone != c.Opponent.BoardZone) return;
                Generic.RemoveMinionFromGame(first);
                var remaining = c.Opponent.BoardZone.Interactable.Select(m => m.Id).ToList();
                if (remaining.Count == 0) return;
                Generic.CreateChoice(c, s, ChoiceType.GENERAL, ChoiceAction.STACK, remaining);
                c.Choice.AfterChooseTask = new CustomTask((game, owner, source, target, stack) => {
                    if (target is Minion second && second.Zone == owner.Opponent.BoardZone)
                        Generic.RemoveMinionFromGame(second);
                });
            }) };
        }
    }
}
