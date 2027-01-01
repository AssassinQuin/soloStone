// 先祖守护者（ULD_207）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class AncestralGuardian
    {
        [LeagueCard("ULD_207", 53408, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（LIFESTEAL, REBORN）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_ULD_207(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [ULD_207] Ancestral Guardian - COST:4 [ATK:4/HP:2]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Lifesteal</b>
			//       <b>Reborn</b>
			// --------------------------------------------------------
			// GameTag:
			// - LIFESTEAL = 1
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_207", new CardDef(new Power
			{
				// TODO [ULD_207] Ancestral Guardian && Test: Ancestral Guardian_ULD_207
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
