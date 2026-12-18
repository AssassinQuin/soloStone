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
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.SimpleTasks
{
	public class AddCardTo : SimpleTask
	{
		private readonly int _amount;
		private readonly Card _card;
		private readonly EntityType _type;

		public AddCardTo(Card card, EntityType type, int amount = 1)
		{
			_card = card;
			_type = type;
			_amount = amount;
		}

		public AddCardTo(string cardId, EntityType type, int amount = 1)
		{
			_card = Cards.FromId(cardId);
			_type = type;
			_amount = amount;
		}


		public override TaskState Process(in Game game, in Controller controller, in IEntity source,
			in IPlayable target,
			in TaskStack stack = null)
		{
			using var historyShuffle = game.Facts.Shuffle(controller.Id);
			var entities = new IPlayable[_amount];

			switch (_type)
			{
                case EntityType.DECK:
                case EntityType.OP_DECK:
                    var destination = _type == EntityType.DECK ? controller : controller.Opponent;
                    for (int i = 0; i < entities.Length; i++)
                    {
                        entities[i] = Entity.FromCard(destination, _card);
                        // 世界抽样：写死的牌 → Fixed（P1 = 它的 AssetId）；塞进对方暗区、效果公开（卧底小鬼这类），
                        // 两边都知道是哪张（R1 第 2 条）→ 顺手设身份标记。
                        HiddenZoneRules.SetProvenance(entities[i], new Provenance(ProvenanceKind.Fixed, _card?.AssetId ?? 0));
                        if (_type == EntityType.OP_DECK) HiddenZoneRules.SetKnownToOpponent(entities[i]);
                        entities[i][GameTag.DISPLAYED_CREATOR] = source.Id;
                    }
                    // PowerHistory.GeneratedShuffle joins consecutive insertions into one spawn scope.
                    for (int i = 0; i < entities.Length && !destination.DeckZone.IsFull; i++)
                        Generic.ShuffleIntoDeck(destination, source, entities[i], revealGenerated: true);
                    return TaskState.COMPLETE;

				case EntityType.HAND:
					for (int i = 0; i < entities.Length; i++)
					{
						entities[i] = Entity.FromCard(controller, _card);
						HiddenZoneRules.SetProvenance(entities[i], new Provenance(ProvenanceKind.Fixed, _card?.AssetId ?? 0));
						entities[i][GameTag.DISPLAYED_CREATOR] = source.Id;
					}

					for (int i = 0; i < entities.Length; i++)
						Generic.AddHandPhase.Invoke(controller, entities[i]);
					return TaskState.COMPLETE;

				case EntityType.OP_HAND:
					for (int i = 0; i < entities.Length; i++)
					{
						entities[i] = Entity.FromCard(controller.Opponent, _card);
						HiddenZoneRules.SetProvenance(entities[i], new Provenance(ProvenanceKind.Fixed, _card?.AssetId ?? 0));
						HiddenZoneRules.SetKnownToOpponent(entities[i]);
						entities[i][GameTag.DISPLAYED_CREATOR] = source.Id;
					}

					for (int i = 0; i < entities.Length; i++)
						Generic.AddHandPhase.Invoke(controller.Opponent, entities[i]);
					return TaskState.COMPLETE;


				default:
					throw new NotImplementedException();
			}
		}
	}
}
