// 灼光战斗法师（DRG_239）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class BlazingBattlemage
    {
        [LeagueCard("DRG_239", 55161, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;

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
		private static void Define_DRG_239(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_239] Blazing Battlemage - COST:1 [ATK:2/HP:2]
			// - Set: dragons, Rarity: common
			// --------------------------------------------------------
			cards.Add("DRG_239", new CardDef(new Power
			{
				// TODO [DRG_239] Blazing Battlemage && Test: Blazing Battlemage_DRG_239
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
