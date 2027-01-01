// 月亮巨人守护者（ULD_721）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class ColossusoftheMoon
    {
        [LeagueCard("ULD_721", 54495, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（DIVINE_SHIELD, REBORN）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_ULD_721(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_721] Colossus of the Moon - COST:10 [ATK:10/HP:10]
			// - Set: uldum, Rarity: legendary
			// --------------------------------------------------------
			// Text: <b>Divine Shield</b>
			//       <b>Reborn</b>
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DIVINE_SHIELD = 1
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_721", new CardDef(new Power
			{
				// TODO [ULD_721] Colossus of the Moon && Test: Colossus of the Moon_ULD_721
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
