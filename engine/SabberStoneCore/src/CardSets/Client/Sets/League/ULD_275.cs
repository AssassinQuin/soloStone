// 白骨怨灵（ULD_275）由 LeagueCard 登记，随从属性取自卡表。
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static class BoneWraith
    {
        [LeagueCard("ULD_275", 54002, UsesLegacy = true)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 关键词（TAUNT, REBORN）在定义标签里，本体只点亮 Implemented。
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
		private static void Define_ULD_275(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - NEUTRAL
			// [ULD_275] Bone Wraith - COST:4 [ATK:2/HP:5]
			// - Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Taunt</b>
			//       <b>Reborn</b>
			// --------------------------------------------------------
			// GameTag:
			// - TAUNT = 1
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_275", new CardDef(new Power
			{
				// TODO [ULD_275] Bone Wraith && Test: Bone Wraith_ULD_275
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
