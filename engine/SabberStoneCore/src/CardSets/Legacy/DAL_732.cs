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
		private static void Define_DAL_732(IDictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [DAL_732] Keeper Stalladris - COST:2 [ATK:2/HP:3]
			// - Set: dalaran, Rarity: legendary
			// --------------------------------------------------------
			// Text: After you cast a <b>Choose One</b> spell, add copies of both choices_to_your_hand.
			// --------------------------------------------------------
			// GameTag:f
			// - ELITE = 1
			// --------------------------------------------------------
			cards.Add("DAL_732", new CardDef(new Power
			{
				Trigger = TriggerBuilder.Type(TriggerType.AFTER_CAST)
					.SetTask(new CustomTask((g, c, s, t, stack) =>
					{
						GenericEffect<Cost, Playable> costEffect = Cost.Effect(EffectOperator.SET, t.Card.Cost);

						for (int i = 0; i < t.ChooseOnePlayables.Length; i++)
						{
							Playable copy = (Playable)Generic.Copy(in c, in s, t.ChooseOnePlayables[i], Zone.HAND);
							costEffect.ApplyTo(copy);
						}
					}))
					.SetCondition(SelfCondition.IsChooseOneCard)
					.SetSource(TriggerSource.FRIENDLY)
			}));
		}
	}
}
