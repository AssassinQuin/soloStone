using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Costs;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class AnubRekhan
    {

        // 充能附魔（RLK_659e，dbf 86185）：「Your next 3 minions this turn cost Armor instead of Mana.」
        // 只作为阿努布雷坎的充能载体出现，自己没有光环效果。
        [LeagueCard("RLK_659e", 86185, Version = "7e237d019a83")]
        internal static void ConfigureCharge(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.TAG_ONE_TURN_EFFECT] = 1;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(ConsumeCharge)
                }
            };
        }
    }
}
