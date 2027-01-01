// 法老祝福（ULD_143）只指定随从。圣盾可被单独消耗，增加攻血和嘲讽的附魔继续保留。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class PharaohsBlessing
    {

        [LeagueCard("ULD_143e", 53828, UsesLegacy = true)]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4), Effects.TauntEff) };
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
{
	using System.Collections.Generic;
	using SabberStoneCore.Actions;
	using SabberStoneCore.Auras;
	using SabberStoneCore.Enchants;
	using SabberStoneCore.Conditions;
	using SabberStoneCore.Enums;
	using SabberStoneCore.Model;
	using SabberStoneCore.Model.Zones;
	using SabberStoneCore.Model.Entities;
	using SabberStoneCore.Tasks;
	using SabberStoneCore.Tasks.SimpleTasks;
	using SabberStoneCore.Triggers;
	using SabberStoneCore.src.Loader;
	// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

	public partial class UldumCardsGen
	{
		private static void Define_ULD_143e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - PALADIN
			// [ULD_143e] Pharaoh's Blessing (*) - COST:0
			// - Set: uldum,
			// --------------------------------------------------------
			// Text: +4/+4, <b>Divine Shield</b>, and <b>Taunt</b>.
			// --------------------------------------------------------
			cards.Add("ULD_143e", new CardDef(new Power
			{
				// TODO [ULD_143e] Pharaoh's Blessing && Test: Pharaoh's Blessing_ULD_143e
				//Enchant = Enchants.Enchants.GetAutoEnchantFromText("ULD_143e")
			}));
		}
	}
}
