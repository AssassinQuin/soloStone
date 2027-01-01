// 蜡烛巨龙的亡语把巨龙的蜡烛洗回己方牌库。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Waxadred
    {
        [LeagueCard("DRG_036", 55104, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { DeathrattleTask = new AddCardTo("DRG_036t", EntityType.DECK) };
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
		private static void Define_DRG_036(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - ROGUE
			// [DRG_036] Waxadred - COST:5 [ATK:7/HP:5]
			// - Race: dragon, Set: dragons, Rarity: legendary
			// --------------------------------------------------------
			// Text: [x]<b>Deathrattle:</b> Shuffle a
			//       Candle into your deck that
			//       resummons Waxadred
			//       when drawn.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - DEATHRATTLE = 1
			// --------------------------------------------------------
			cards.Add("DRG_036", new CardDef(new Power
			{
				// TODO [DRG_036] Waxadred && Test: Waxadred_DRG_036
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
