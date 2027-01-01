using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class LostCityQuestRewards
    {
        [LeagueCard("UNG_920t1", 41367, StandardModule = true, UsesLegacy = true)]
        internal static void Carnassa(Card card)
        {
            Supported(card); card.Text = "<b>Rush</b>\n<b>Battlecry:</b> Shuffle 20 Raptors into your deck.";
            card.Tags[GameTag.RUSH] = 1; card.Rush = true; card.Tags[(GameTag)1078] = 42013;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => {
                for (int i = 0; i < 20 && !c.DeckZone.IsFull; i++)
                {
                    var brood = Entity.FromCard(c, Cards.FromId("UNG_920t2"), new EntityData {
                        [GameTag.ZONE] = (int)Zone.DECK, [GameTag.DISPLAYED_CREATOR] = s.Id
                    });
                    Generic.ShuffleIntoDeck(c, s, brood);
                }
            }) };
        }
    }
}

namespace SabberStoneCore.CardSets
{
	#region copyright
	// SabberStone, Hearthstone Simulator in C# .NET Core
	// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
	//
	// SabberStone is free software: you can redistribute it and/or modify
	// it under the terms of the GNU Affero General Public License as
	// published by the Free Software Foundation, either version 3 of the
	// License.
	// SabberStone is distributed in the hope that it will be useful,
	// but WITHOUT ANY WARRANTY; without even the implied warranty of
	// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
	// GNU Affero General Public License for more details.
	#endregion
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

	public partial class UngoroCardsGen
	{
		private static void Define_UNG_920t1(IDictionary<string, CardDef> cards)
		{
			// ---------------------------------------- MINION - HUNTER
			// [UNG_920t1] Queen Carnassa (*) - COST:5 [ATK:8/HP:8]
			// - Race: beast, Set: ungoro,
			// --------------------------------------------------------
			// Text: <b>Battlecry:</b> Shuffle 15 Raptors into your deck.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - BATTLECRY = 1
			// --------------------------------------------------------
			cards.Add("UNG_920t1", new CardDef(new Power
			{
				PowerTask = new AddCardTo("UNG_076t1", EntityType.DECK, 15)
			}));
		}
	}
}
