// 废土刺客（ULD_274）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class WastelandAssassin
    {
        [LeagueCard("ULD_274", 54000, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（STEALTH, REBORN）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_ULD_274(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_274] Wasteland Assassin - COST:5 [ATK:4/HP:2]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Stealth</b>
			//       <b>Reborn</b>
			// --------------------------------------------------------
			// GameTag:
			// - STEALTH = 1
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_274", new CardDef(new Power
			{
				// TODO [ULD_274] Wasteland Assassin && Test: Wasteland Assassin_ULD_274
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
