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

namespace SabberStoneCore.CardSets.Standard
{
	public partial class UldumCardsGen
	{
		private static void Define_ULD_216(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [ULD_216] Puzzle Box of Yogg-Saron - COST:10
			// - Fac: neutral, Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: Cast 10 random spells <i>(targets chosen randomly).</i>
			// --------------------------------------------------------
			cards.Add("ULD_216", new CardDef(new Power
			{
				// TODO [ULD_216] Puzzle Box of Yogg-Saron && Test: Puzzle Box of Yogg-Saron_ULD_216
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
