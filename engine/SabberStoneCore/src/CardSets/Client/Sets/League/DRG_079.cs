// 辟法巨龙（DRG_079）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class EvasiveWyrm
    {
        [LeagueCard("DRG_079", 55429, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（RUSH, DIVINE_SHIELD, CANT_BE_TARGETED_BY_SPELLS, CANT_BE_TARGETED_BY_HERO_POWERS）在定义标签里，本体只点亮 Implemented。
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

	public partial class DragonsCardsGen
	{
		private static void Define_DRG_079(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_079] Evasive Wyrm - COST:6 [ATK:5/HP:3]
			// - Race: dragon, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Divine Shield</b>. <b>Rush</b>.
			//       Can't be targeted by spells or Hero Powers.
			// --------------------------------------------------------
			// GameTag:
			// - DIVINE_SHIELD = 1
			// - CANT_BE_TARGETED_BY_SPELLS = 1
			// - CANT_BE_TARGETED_BY_HERO_POWERS = 1
			// - RUSH = 1
			// - 1211 = 1
			// --------------------------------------------------------
			cards.Add("DRG_079", new CardDef(new Power
			{
				// TODO [DRG_079] Evasive Wyrm && Test: Evasive Wyrm_DRG_079
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
