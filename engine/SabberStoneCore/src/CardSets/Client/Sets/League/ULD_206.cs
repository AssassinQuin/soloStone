// 焦躁的木乃伊（ULD_206）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class RestlessMummy
    {
        [LeagueCard("ULD_206", 53407, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（RUSH, REBORN）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_ULD_206(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARRIOR
			// [ULD_206] Restless Mummy - COST:4 [ATK:3/HP:2]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Rush</b>
			//       <b>Reborn</b>
			// --------------------------------------------------------
			// GameTag:
			// - RUSH = 1
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_206", new CardDef(new Power
			{
				// TODO [ULD_206] Restless Mummy && Test: Restless Mummy_ULD_206
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
