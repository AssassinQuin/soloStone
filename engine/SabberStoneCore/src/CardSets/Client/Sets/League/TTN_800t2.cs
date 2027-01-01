using System;
using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class GolgannethTheThunderer
    {

        // 天空之王（TTN_800t2，dbf 96912）：「对另一个随从造成 20 点伤害。」高戈奈斯自己不是合法目标：列技能的目标时
        // 按 SourceTargetingPredicate 不列自己（REQ_NONSELF_TARGET 对技能牌只是「要有目标」，不排除自己），任务里再挡一道。
        [LeagueCard("TTN_800t2", 96912, Version = "a7a526df646b")]
        internal static void ConfigureSkies(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0, [PlayReq.REQ_NONSELF_TARGET] = 0 });
                card.SourceTargetingPredicate = (source, target) => !ReferenceEquals(source, target);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (ReferenceEquals(t, s)) return;
                new DamageTask(20, EntityType.TARGET).Process(g, c, s, t, k);
            }) };
        }
    }
}
