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
		private static void Define_DAL_185(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - WARLOCK
			// [DAL_185] Aranasi Broodmother - COST:6 [ATK:4/HP:6]
			// - Race: demon, Fac: neutral, Set: dalaran, Rarity: common
			// --------------------------------------------------------
			// Text: [x]<b>Taunt</b>
			//       When you draw this, restore
			//       4 Health to your hero.
			// --------------------------------------------------------
			// GameTag:
			// - TAUNT = 1
			// - TOPDECK = 1
			// --------------------------------------------------------
			cards.Add("DAL_185", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new HealTask(4, EntityType.HERO)
                }
			}));
		}
	}
}
