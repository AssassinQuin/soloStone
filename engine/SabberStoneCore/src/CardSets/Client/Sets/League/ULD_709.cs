// 重甲暴徒在己方英雄发起攻击时提供护甲。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ArmoredGoon
    {
        [LeagueCard("ULD_709", 54390, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK) {
                TriggerSource = TriggerSource.HERO, SingleTask = new ArmorTask(5)
            } };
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
		private static void Define_ULD_709(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [ULD_709] Armored Goon - COST:6 [ATK:6/HP:7]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: Whenever your hero attacks, gain 5 Armor.
			// --------------------------------------------------------
			cards.Add("ULD_709", new CardDef(new Power
			{
				// TODO [ULD_709] Armored Goon && Test: Armored Goon_ULD_709
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
