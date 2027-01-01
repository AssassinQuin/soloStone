using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class RuniTemporalGuardian
    {
        [LeagueCard("TIME_EVENT_998", 121676, StandardModule = true)]
        internal static void Configure(Card card)
        {
 card.Implemented = true;
            // 押送归还申报（Actions.HandTimelineRules 读）：e1 押送手牌，回合开始经 e2 归还强化。
            Actions.HandTimelineRules.DeclareEscrow("TIME_EVENT_998e1", "TIME_EVENT_998e2");
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => HandTimelineRules.SendMinions((IPlayable)s)) };
        }
        [LeagueCard("TIME_EVENT_998e1", 123414, StandardModule = true)]
        internal static void Schedule(Card card)
 { card.Implemented = true; card.Power = new Power(); }
        [LeagueCard("TIME_EVENT_998e2", 123415, StandardModule = true)]
        internal static void Buff(Card card)
 { card.Implemented = true; card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(5)) }; }
    }
}
