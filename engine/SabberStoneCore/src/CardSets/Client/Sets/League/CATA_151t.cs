using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class AzsharaOceanLord
    {
        [LeagueCard("CATA_151t", 124108, StandardModule = true)]
        internal static void ConfigureTentacle(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                TriggerSource=TriggerSource.SELF, SingleTask = new CustomTask((g,c,s,t,stack) => {
                    var amount = new TaskStack { Number=s[GameTag.TAG_SCRIPT_DATA_NUM_1] };
                    new AddEnchantmentTask("CATA_151te",EntityType.HERO,useScriptTag:true).Process(g,c,s,t,amount);
                }) } };
        }
    }
}
