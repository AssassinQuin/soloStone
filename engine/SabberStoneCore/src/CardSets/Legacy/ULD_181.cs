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
		private static void Define_ULD_181(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- SPELL - SHAMAN
			// [ULD_181] Earthquake - COST:7
			// - Set: uldum, Rarity: rare
			// --------------------------------------------------------
			// Text: Deal $5 damage to all minions, then deal $2 damage to all minions. @spelldmg
			// --------------------------------------------------------
			cards.Add("ULD_181", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
                    new DamageTask(5, EntityType.ALLMINIONS, true),
                    new CustomTask((g,c,s,t,stack) => g.DeathProcessingAndAuraUpdate()),
                    new DamageTask(2, EntityType.ALLMINIONS, true))
			}) { Configure = card => {
                card.Text = "Deal $5 damage to all minions, then deal $2 damage to all minions.";
                card.RefTags.Clear();
            } });
		}
	}
}
