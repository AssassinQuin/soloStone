using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class SargerasTheDestroyer
    {

        // 邪能灌注（TTN_960t4e2，dbf 105567）：「从本随从召唤的恶魔具有 +2 生命和嘲讽。」挂在传送门身上，
        // 效果本身走 FelFueledTag 这个记号；这里的空附魔只是让 AddEnchantmentBlock 有个合法的 Power。
        [LeagueCard("TTN_960t4e2", 105567, Version = "e25b192596f8")]
        internal static void ConfigureFelFueledPortal(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant() };
        }
    }
}
