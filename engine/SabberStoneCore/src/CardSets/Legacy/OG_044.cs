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
using static SabberStoneCore.Tasks.SimpleTasks.RitualTask;
using SabberStoneCore.src.Loader;
// ReSharper disable RedundantEmptyObjectOrCollectionInitializer

namespace SabberStoneCore.CardSets
{
	public partial class OgCardsGen
	{
		private static void Define_OG_044(Dictionary<string, CardDef> cards)
		{
			// ----------------------------------------- MINION - DRUID
			// [OG_044] Fandral Staghelmh - COST:4 [ATK:3/HP:5]
			// - Set: og, Rarity: legendary
			// --------------------------------------------------------
			// Text: Your <b>Choose One</b> cards and powers have both effects combined.
			// --------------------------------------------------------
			// GameTag:
			// - ELITE = 1
			// - AURA = 1
			// --------------------------------------------------------

			cards.Add("OG_044", new CardDef(new Power
			{
				// TODO Test: Fandral Staghelm_OG_044
				//[irc] NightKev there's no "choose one" card where you can meet one but not the other playreq
				//[irc] NightKev no wait
				//[irc] NightKev there is an extremely niche case
				//[irc] NightKev you have two uh...
				//[irc] NightKev !card wee spellstopper
				//[irc] boombot7 Wee Spellstopper  [GVG_122 GVG][Mage Minion][4  mana, 2 / 5]:  Adjacent minions can't be targeted by spells or Hero Powers.   Bane of spellcasters and spelling bees everywhere.
				//[irc] NightKev yeah that one
				//[irc] NightKev you have two of those next to each other and place fandral on either end of the board and there are zero other minions on the board
				//[irc] NightKev then you would be unable to play starfall because it has no targets
				Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.CHOOSE_BOTH, EffectOperator.SET, 1))
			}));
		}
	}
}
