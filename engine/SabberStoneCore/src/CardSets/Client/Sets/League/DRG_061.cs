// 旋翼机（DRG_061）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class Gyrocopter
    {
        [LeagueCard("DRG_061", 55406, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（RUSH, WINDFURY）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_DRG_061(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [DRG_061] Gyrocopter - COST:6 [ATK:4/HP:5]
			// - Race: mechanical, Set: dragons, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Rush</b>
			//       <b>Windfury</b>
			// --------------------------------------------------------
			// GameTag:
			// - WINDFURY = 1
			// - RUSH = 1
			// --------------------------------------------------------
			cards.Add("DRG_061", new CardDef(new Power
			{
				// TODO [DRG_061] Gyrocopter && Test: Gyrocopter_DRG_061
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
