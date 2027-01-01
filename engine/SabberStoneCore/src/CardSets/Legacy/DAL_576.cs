using System;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets.Standard
{
	public partial class DalaranCardsGen
	{
		private static void Define_DAL_576(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DAL_576] Kirin Tor Tricaster - COST:4 [ATK:3/HP:3]
			// - Set: dalaran, Rarity: rare
			// --------------------------------------------------------
			// Text: <b>Spell Damage +3</b>
			//       Your spells cost (1) more.
			// --------------------------------------------------------
			// GameTag:
			// - SPELLPOWER = 3
			// - AURA = 1
			// --------------------------------------------------------
			cards.Add("DAL_576", new CardDef(new Power
			{
				Aura = new Aura(AuraType.HAND, "DAL_576e")
				{
					Condition = SelfCondition.IsSpell
				}
			}));
		}
	}
}
