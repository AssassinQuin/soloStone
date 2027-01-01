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
		private static void Define_ULD_217(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [ULD_217] Micro Mummy - COST:2 [ATK:1/HP:2]
			// - Race: mechanical, Set: uldum, Rarity: epic
			// --------------------------------------------------------
			// Text: [x]<b>Reborn</b>
			//       At the end of your turn, give
			//       another random friendly
			//       minion +1 Attack.
			// --------------------------------------------------------
			// GameTag:
			// - REBORN = 1
			// --------------------------------------------------------
			cards.Add("ULD_217", new CardDef(new Power
			{
				Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = ComplexTask.Create(new IncludeTask(EntityType.MINIONS_NOSOURCE),
                        new RandomTask(1, EntityType.STACK), new AddEnchantmentTask("ULD_217e", EntityType.STACK))
                }
			}) { Configure = card => card.SetPrintedRaces(Race.MECHANICAL, Race.UNDEAD) });
		}
	}
}
