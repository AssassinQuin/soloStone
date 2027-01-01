using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class YshaarjTitanBane
    {
        internal const int DbfId = 131851;
        internal static OfflinePoolFilter Filter() => OfflinePoolFilter.Random(type:CardType.MINION,minCost:8);
        [OfflinePool("BE_784",DbfId)]
        internal static PoolRequirement[] Pools() => new[] { new PoolRequirement("8-plus-minion",Filter(),new[] { "NEUTRAL" }, destination: PoolDestination.Summon) };
        private static int Paid(IPlayable s) {
            var q = s.Game.HistoryFacts.Query;
            var plays = q.Plays().Where(f => f.ControllerId == s.Controller.Id && f.CardType == CardType.MINION).Select(f => f.PlayId).ToHashSet();
            return q.Payments().Where(f => f.ControllerId == s.Controller.Id && plays.Contains(f.RelatedPlayId)).Sum(f => f.Mana);
        }
        private static bool Ready(IPlayable s) {
            var quote = CostRules.Quote(s.Controller,s);
            return Paid(s) + (s.Zone == s.Controller.HandZone && quote.Kind == CostPaymentKind.Mana ? quote.Amount : 0) >= 30;
        }
        private static int Remaining(IPlayable s) => Math.Max(0,30-Paid(s));
        internal static readonly SuspendableTask Abilities = OldGodRules.Recipe("engine/old-god/yshaarj/v1",
            OldGodRules.Branch("engine/old-god/yshaarj/gaze/v1",0,OldGodRules.Power((g,c,s,t,stack) => MythicalTerror.ForceAll().Process(g,c,s,t,stack))),
            OldGodRules.Branch("engine/old-god/yshaarj/might/v1",1,
                OldGodRules.Power((g,c,s,t,stack) => {
                    var body = (Minion)s;
                    var adjacent = body.GetAdjacentMinions().Where(m => !m.IsDead).ToArray();
                    Generic.AddEnchantmentBlock(g,Cards.FromId("BE_784t2e"),g.IdEntityDic[stack.Number2],body,
                        adjacent.Sum(m => m.AttackDamage),adjacent.Sum(m => m.Health));
                })),
            OldGodRules.Branch("engine/old-god/yshaarj/spawn/v1",2,
                OldGodRules.Power((g,c,s,t,stack) => {
                    var ctx = new EffectContext(g,c.Id,stack.Number2);
                    var pick = ctx.PickRandomCard(Filter(),recipeDbfId:DbfId);
                    if (pick == null) return;
                    ctx.Summon(pick.Id); ctx.AddToHand(pick.Id);
                })),
            OldGodRules.Branch("engine/old-god/yshaarj/domain/v1",3,
                OldGodRules.Power((g,c,s,t,stack) => Generic.AddEnchantmentBlock(g,Cards.FromId("BE_784t4e"),g.IdEntityDic[stack.Number2],c))));
 private static void Token(Card card) { card.Implemented = true; }
    }
}
