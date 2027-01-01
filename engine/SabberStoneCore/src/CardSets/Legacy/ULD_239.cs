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
		private static void Define_ULD_239(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------- SPELL - MAGE
			// [ULD_239] Flame Ward - COST:3
			// - Fac: neutral, Set: uldum, Rarity: common
			// --------------------------------------------------------
			// Text: <b>Secret:</b> After a minion attacks your hero, deal $3 damage to all enemy minions. @spelldmg
			// --------------------------------------------------------
			// GameTag:
			// - SECRET = 1
			// --------------------------------------------------------
			cards.Add("ULD_239", new CardDef(new Power
			{
				// TODO [ULD_239] Flame Ward && Test: Flame Ward_ULD_239
				//PowerTask = null,
				//Trigger = null,
			}));
		}
	}
}
