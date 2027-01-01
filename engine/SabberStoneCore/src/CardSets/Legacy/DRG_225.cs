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
	public partial class DragonsCardsGen
	{
		private static void Define_DRG_225(IDictionary<string, CardDef> cards)
		{
			// --------------------------------------- MINION - PALADIN
			// [DRG_225] Sky Claw - COST:3 [ATK:1/HP:2]
			// - Race: mechanical, Set: dragons, Rarity: rare
			// --------------------------------------------------------
			// Text: Your other Mechs
			//       have +1 Attack.
			//       <b>Battlecry:</b> Summon two 1/1 Microcopters.
			// --------------------------------------------------------
			// GameTag:
			// - BATTLECRY = 1
			// - AURA = 1
			// --------------------------------------------------------
			cards.Add("DRG_225", new CardDef(new Power
			{
				PowerTask = new SummonTask("DRG_225t", 2),
                Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, "DRG_225e") { Condition = SelfCondition.IsRace(Race.MECHANICAL) }
			}));
		}
	}
}
