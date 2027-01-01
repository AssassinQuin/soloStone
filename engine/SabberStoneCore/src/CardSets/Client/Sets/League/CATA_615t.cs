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
        [LeagueCard("CATA_615t", 123397, StandardModule = true)]
        internal static void ConfigureWorgen(Card card)
        {
 card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                var power = c.Hero.HeroPower;
                if (power.Card.Id == BasicHeroPowerRules.PowerId(c.BaseClass))
                {
                    string upgraded = power.Card.Id switch {
                        "CS1h_001" => "AT_132_PRIEST", "CS2_017" => "AT_132_DRUID", "CS2_034" => "AT_132_MAGE",
                        "CS2_049" => "AT_132_SHAMAN", "CS2_056" => "AT_132_WARLOCK", "CS2_083b" => "AT_132_ROGUE",
                        "CS2_101" => "AT_132_PALADIN", "CS2_102" => "AT_132_WARRIOR", "DS1h_292" => "AT_132_HUNTER",
                        "HERO_10bp" => "HERO_10bp2", "HERO_11bp" => "HERO_11bp2", _ => null
                    };
                    if (upgraded != null)
                    {
                        new ReplaceHeroPower(Cards.FromId(upgraded)).Process(g, c, s, null);
                        BasicHeroPowerRules.EnrollPowerAuras(c, c.Hero.HeroPower);
                    }
                }
                // shortcut: current-power cost only; later replacement lifetime awaits a Genn trace.
                Generic.AddEnchantmentBlock(g, Cards.FromId("CATA_615e"), (IPlayable)s, c.Hero.HeroPower);
            }) };
        }
    }
}
