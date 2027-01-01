// 鱼人木乃伊（ULD_723）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Murmy
    {
        [LeagueCard("ULD_723", 54730, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（REBORN）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_ULD_723(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_723] Murmy - COST:1 [ATK:1/HP:1]
			// - Race: murloc, Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Reborn</b>
			// --------------------------------------------------------
			// GameTag:
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_723", new CardDef(new Power
			{
				// TODO [ULD_723] Murmy && Test: Murmy_ULD_723
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
