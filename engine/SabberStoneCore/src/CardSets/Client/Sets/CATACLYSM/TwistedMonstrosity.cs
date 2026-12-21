using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class TwistedMonstrosity
    {
        internal const int DbfId = 123119;
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                TriggerActivation = TriggerActivation.HAND,
                SingleTask = new CustomTask((g,c,s,t,stack) => {
                    if (s is Minion m && g.CurrentPlayer == c && m.Zone == c.HandZone) ReplacePair(m);
                })
            } };
        }

        // 换关键词对（这张卡自己的机制，2026-12-21 从 BonusEffects 搬回卡文件）：回合末在手里时，
        // 把身上这对关键词换成另一对没带过的。Pool 是引擎侧的关键词全集（BonusEffects）。
        private static void ReplacePair(Minion target)
        {
            if (target.Zone != target.Controller.HandZone) return;
            var old = new[] { (GameTag)target[BonusEffects.Keyword1], (GameTag)target[BonusEffects.Keyword2] };
            var pairs = new List<(GameTag First, GameTag Second)>();
            for (int i = 0; i < BonusEffects.Pool.Count; i++)
                for (int j = i + 1; j < BonusEffects.Pool.Count; j++)
                    if (!(old.Contains(BonusEffects.Pool[i]) && old.Contains(BonusEffects.Pool[j])))
                        pairs.Add((BonusEffects.Pool[i], BonusEffects.Pool[j]));
            var pair = pairs[target.Game.Random.Next(pairs.Count)];
            foreach (var keyword in old)
            {
                var tag = keyword == BonusEffects.Elusive ? GameTag.CANT_BE_TARGETED_BY_SPELLS : keyword;
                bool separateGrant = target.AppliedEnchantments?.Any(e => e.Power.Enchant?.Effects.Any(
                    effect => effect.Tag == tag && effect.Value > 0) == true) == true;
                BonusEffects.Set(target, keyword, separateGrant);
            }
            // In hand these are intrinsic tags, without Rush readiness changes or accumulating-grant exclusions.
            foreach (var keyword in new[] { pair.First, pair.Second })
                BonusEffects.Set(target, keyword, true);
            target[BonusEffects.Keyword1] = (int)pair.First;
            target[BonusEffects.Keyword2] = (int)pair.Second;
        }
    }
}
