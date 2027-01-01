using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class IdoOfTheThreshfleet
    {
        [LeagueCard("TLC_241", 117951, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.RetainedSpellId = "TLC_241t"; // 自己发出的留手法术：引擎按这个声明找供给者，不点名卡牌 ID。
        }
        [LeagueCard("TLC_241t", 117953, StandardModule = true)]
        internal static void ConfigureSpell(Card card)
        {
 card.Implemented = true;
            card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq,int> {
                [PlayReq.REQ_TARGET_TO_PLAY] = 0, [PlayReq.REQ_MINION_TARGET] = 0 });
            card.Power = new Power { PowerTask = new CustomTask((g,c,s,t,stack) => {
                if (!(t is Minion minion) || minion.Zone != minion.Controller.BoardZone) return;
                Generic.AddEnchantmentBlock(g,Cards.FromId("TLC_241e"),(IPlayable)s,minion);
                minion.HasDivineShield = true;
            }) };
        }
        [LeagueCard("TLC_241e", 119685, StandardModule = true)]
        internal static void ConfigureBuff(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) };
        }
    }
}
