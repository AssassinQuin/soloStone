using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AshalonRidgeGuardian
    {
        [LeagueCard("TLC_229t14", 120778, StandardModule = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            var choose = new DiscoverThenContinueTask((g, c, s, stack) => Adaptations.ChooseNElements(3, g.Random).Select(Cards.FromId).ToArray());
            var remember = new CustomTask((g, c, s, t, stack) => {
                var chosen = stack.Playables.Single();
                var memory = Enchantment.GetInstance(c, (IPlayable)s, c, Cards.FromId("TLC_229t14e"));
                memory[GameTag.TAG_SCRIPT_DATA_NUM_1] = chosen.Card.AssetId;
                if (s is Minion minion && minion.Zone == c.BoardZone) Apply(memory, minion);
            });
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("client/TLC_229t14/v1", choose, remember, choose, remember) };
        }
    }
}
