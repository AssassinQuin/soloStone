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
		private static void Define_DAL_609(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ MINION - MAGE
			// [DAL_609] Kalecgos - COST:10 [ATK:4/HP:12]
			// - Race: dragon, Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: Your first spell each
			//       turn costs (0).
			//       <b>Battlecry:</b> <b>Discover</b>
			//       a spell.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// - AURA = 1
			// - DISCOVER = 1
			// --------------------------------------------------------
			cards.Add("DAL_609", new CardDef(new Power
			{
				Aura = new SwitchingAura(AuraType.HAND, SelfCondition.SpellsPlayedThisTurn(0),
					TriggerType.CAST_SPELL, Effects.SetCost(0))
				{
					Condition = SelfCondition.IsSpell
				},
				PowerTask = new DiscoverTask(CardType.SPELL)
			}));
		}
	}
}
