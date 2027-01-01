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
        [LeagueCard("DREAM_02",301, StandardModule = true, UsesLegacy = true)]
        internal static void Awakens(Card card)
        {
            card.Implemented=true;
            card.Power=new Power { PowerTask=new CustomTask((g,c,s,t,stack)=>{
                var ids = c.BoardZone.GetAll().Concat(c.Opponent.BoardZone.GetAll()).Where(m=>!Ysera.Contains(m.Card.Id))
                    .Cast<ICharacter>().Append(c.Hero).Append(c.Opponent.Hero).Select(m=>m.Id).ToArray();
                new EffectContext(g,c.Id,s.Id,stack:stack).DamageBatch(ids,5,spellDamage:true);
            }) };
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
		private static void Define_DREAM_02(IDictionary<string, CardDef> cards)
		{
			// ------------------------------------------ SPELL - DREAM
			// [DREAM_02] Ysera Awakens (*) - COST:2
			// - Set: expert1,
			// --------------------------------------------------------
			// Text: Deal $5 damage to all characters except Ysera. @spelldmg
			// --------------------------------------------------------
			cards.Add("DREAM_02", new CardDef(new Power
			{
				PowerTask = ComplexTask.Create(
					new IncludeTask(EntityType.ALL),
					new FilterStackTask(new SelfCondition(p => p.Card.Name != "Ysera")),
					new DamageTask(5, EntityType.STACK, true))
			}));
		}
	}
}
