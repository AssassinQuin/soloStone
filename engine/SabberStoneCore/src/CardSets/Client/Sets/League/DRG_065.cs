// 角鹰兽（DRG_065）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Hippogryph
    {
        [LeagueCard("DRG_065", 55415, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（RUSH, TAUNT）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_DRG_065(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_065] Hippogryph - COST:4 [ATK:2/HP:6]
			// - Race: beast, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Rush</b>
			//       <b>Taunt</b>
			// --------------------------------------------------------
			// GameTag:
			// - TAUNT = 1
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DRG_065", new CardDef(new Power
			{
				// TODO [DRG_065] Hippogryph && Test: Hippogryph_DRG_065
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
