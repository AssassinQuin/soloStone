using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class GennCursedKing
    {
        [LeagueCard("HERO_11bp2", 79943, StandardModule = true)]
        internal static void ConfigureDeathKnight(Card card)
        {
 card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_NUM_MINION_SLOTS, 1 } });
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                if (c.BoardZone.IsFull) return;
                var ghoul = (Minion)Entity.FromCard(c, Cards.FromId("HERO_11bpt"), new EntityData {
                    [GameTag.ZONE] = (int)Zone.PLAY, [GameTag.DISPLAYED_CREATOR] = s.Id
                });
                ghoul.AttackDamage = 2;
                Generic.SummonBlock(g, ghoul, -1, s);
            }) };
        }
    }
}
