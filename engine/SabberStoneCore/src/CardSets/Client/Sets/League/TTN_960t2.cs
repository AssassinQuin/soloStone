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

        // 送入虚空！（TTN_960t2，dbf 97706）：「将所有其他随从送入扭曲虚空。」不是消灭：移出对局，不走死亡、不触发亡语
        // （Wiki 注明）。移出对局走引擎自己的 Generic.RemoveMinionFromGame（照吞食者穆坦努斯的写法，也同幕后写生人
        // TitanographerOsk.Banish）；三个技能都要有友方传送门才有效果（Wiki：All of Sargeras' abilities depend on
        // The Twisting Nether）。传送门是 UNTOUCHABLE，Interactable 看不见它，自然留下；发技能的泰坦自己除外。
        [LeagueCard("TTN_960t2", 97706, Version = "a15996d3621a")]
        internal static void ConfigureToTheVoid(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (FriendlyPortal(c) == null) return;
                var titan = (Minion)s;
                foreach (var board in new[] { c.BoardZone, c.Opponent.BoardZone })
                    foreach (var minion in board.Interactable)
                    {
                        if (minion.Id == titan.Id) continue;
                        Generic.RemoveMinionFromGame(minion);
                    }
            }) };
        }
    }
}
