using System;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class Shaladrassil
    {
        [LeagueCard("DREAM_04",808, StandardModule = true, UsesLegacy = true)]
        internal static void Dream(Card card)
        {
            card.Implemented=true;
            card.SetPlayRequirements(new Dictionary<PlayReq,int>{{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0}});
            card.Power=new Power {PowerTask=new ReturnHandTask(EntityType.TARGET)};
        }
    }
}

namespace SabberStoneCore.CardSets.Standard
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
	using System.Linq;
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

	public partial class Expert1CardsGen
	{
		private static void Define_DREAM_04(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DREAM
			// [DREAM_04] Dream (*) - COST:0
			// - Set: expert1,
			// --------------------------------------------------------
			// Text: Return a minion to its owner's hand.
			// --------------------------------------------------------
			// PlayReq:
			// - REQ_TARGET_TO_PLAY = 0
			// - REQ_MINION_TARGET = 0
			// --------------------------------------------------------
			cards.Add("DREAM_04", new CardDef(new Dictionary<PlayReq, int>() {{PlayReq.REQ_TARGET_TO_PLAY,0},{PlayReq.REQ_MINION_TARGET,0}}, new Power
			{
				PowerTask = new ReturnHandTask(EntityType.TARGET)
			}));
		}
	}
}
