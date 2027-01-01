using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Wickerfang
    {
        [LeagueCard("CATA_139", 122976, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power();
            ColossalRules.Declare(card, "CATA_139t", "CATA_139t2", "CATA_139t3", "CATA_139t4");
            StatGainRules.DeclareListener(card, (body, gain) => {
                if (!(gain.Sender is Minion leg) || leg.Controller != body.Controller
                    || leg.Zone != body.Controller.BoardZone || !IsLeg(leg.Card.Id)) return;
                Generic.AddEnchantmentBlock(body.Game, Cards.FromId("CATA_139e"), body, body, gain.Attack, gain.Health);
            });
        }
    }
}
