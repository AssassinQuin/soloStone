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
		private static void Define_DAL_548e(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------- ENCHANTMENT - NEUTRAL
			// [DAL_548e] Arcane Expansion (*) - COST:0
			// - Set: dalaran,
			// --------------------------------------------------------
			// Text: Increased <b>Spell Damage</b>.
			// --------------------------------------------------------
			cards.Add("DAL_548e", new CardDef(new Power
			{
				Enchant = new OngoingEnchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2))
			}));
		}
	}
}
