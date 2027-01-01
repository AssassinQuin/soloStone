using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.CardSets.Client;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class CultivatingSprite
    {
        [LeagueCard("MEND_100t", BulbDbfId, StandardModule = true)]
        internal static void ConfigureBulb(Card card)
        {
            card.Implemented = true;
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, Tier);
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerActivation = TriggerActivation.HAND,
                    SingleTask = new CustomTask((g, c, s, t, stack) => {
                        var progress = PayloadRules.Entries(s, BulbDbfId).SingleOrDefault()
                            ?? PayloadRules.StoreValue(s, BulbDbfId, 1, PayloadPolicy.Copy);
                        progress[PayloadRules.Value] = checked(progress[PayloadRules.Value] + 1);
                        s[GameTag.TAG_SCRIPT_DATA_NUM_1] = progress[PayloadRules.Value];
                    })
                },
                PowerTask = new CustomTask((g, c, s, t, stack) => {
                    int tier = Tier((IPlayable)s);
                    var work = new TaskStack();
                    for (int i = 0; i < 3 && g.State != State.COMPLETE; i++)
                    {
                        work.Number = tier;
                        var chosen = new EffectContext(g, c.Id, s.Id, stack: work)
                            .PickRandomCard(Filter(), PoolCostBinding.StackNumber, BulbDbfId);
                        if (chosen == null) continue;
                        var spell = Entity.FromCard(c, chosen, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                        new PlayTask(PlayType.SPELL, true).Process(g, c, s, null,
                            new TaskStack { Playables = new[] { spell } });
                    }
                })
            };
        }
    }
}
