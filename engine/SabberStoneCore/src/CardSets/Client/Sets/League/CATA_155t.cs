using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class ArisenOnyxia
    {
        [LeagueCard("CATA_155t", 124139, StandardModule = true)]
        internal static void ConfigureWing(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new CustomTask((g, c, s, t, stack) => {
                    var poolStack = new TaskStack { Number = ((IPlayable)s)[GameTag.TAG_SCRIPT_DATA_NUM_1] };
                    var ctx = new EffectContext(g, c.Id, s.Id, stack: poolStack);
                    var definition = ctx.PickRandomCard(OfflinePoolFilter.Random(type: CardType.MINION), PoolCostBinding.StackNumber, s.Card.AssetId);
                    if (definition == null) return;
                    var generated = (Playable)Entity.FromCard(c, definition, new EntityData { [GameTag.DISPLAYED_CREATOR] = s.Id });
                    var actor = Enchantment.GetInstance(c, (IPlayable)s, generated, Cards.FromId("CATA_155e2"));
                    CostRules.AddPaymentOverride(generated, CostPaymentKind.Health, g.Turn, actor.Id);
                    Generic.AddHandPhase(c, generated);
                }) } };
        }
    }
}
