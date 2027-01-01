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
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.SimpleTasks
{
	public enum SummonSide
	{
		// summoning on the last position on the right side
		DEFAULT,

		// summoning at the minion's slot; locations use their shared effect-summon placement
		LEFT,

		// summoning right of the minion
		RIGHT,

		// summoning at the last position of the source
		DEATHRATTLE,

		// summoning at a given position in the stack number
		NUMBER,

		// summoning by spell, currently like default
		SPELL,

		// summoning on the right side and left side alternately.
		ALTERNATE
	}

	public class SummonTask : SimpleTask
	{
		private readonly bool _addToStack;
		private readonly int _amount = 1;

		public SummonTask(SummonSide side = SummonSide.DEFAULT, Card card = null, bool removeFromStack = false,
			bool addToStack = false, int amount = 1)
		{
			Card = card;
			RemoveFromStack = removeFromStack;
			Side = side;
			_addToStack = addToStack;
			_amount = amount;
		}

		public SummonTask(string cardId, SummonSide side = SummonSide.DEFAULT, bool addToStack = false)
		{
			Card = Cards.FromId(cardId);
			RemoveFromStack = false;
			Side = side;
			_addToStack = addToStack;
		}

		public SummonTask(string cardId, int amount, SummonSide side = SummonSide.DEFAULT)
		{
			Card = Cards.FromId(cardId);
			_amount = amount;
			Side = side;
		}

		public Card Card { get; set; }

		public bool RemoveFromStack { get; set; }

		public SummonSide Side { get; set; }

		public override TaskState Process(in Game game, in Controller controller, in IEntity source,
			in IPlayable target,
			in TaskStack stack = null)
		{
            if (Card?.Type == CardType.LOCATION ||
                (Card == null && stack?.Playables.Count > 0 && stack.Playables[0] is BoardObject))
                return TaskState.STOP;
			if (Card == null && stack?.Playables.Count == 0)
				return TaskState.COMPLETE;

			int alternateCount = 0;

			for (int i = 0; i < _amount; ++i)
			{
				if (controller.BoardZone.IsFull)
				{
					if (Card == null && stack?.Playables.Count > 0)
					{
						IPlayable m = stack.Playables[0];
						if (m.Zone == null)
							m.Controller.GraveyardZone.Add(stack.Playables[0]);
					}

					return TaskState.STOP;
				}

				Minion summonEntity = null;
				if (Card != null)
				{
					summonEntity = Entity.FromCard(controller, Card,
						new EntityData
						{
							{GameTag.ZONE, (int) Zone.PLAY},
							{GameTag.DISPLAYED_CREATOR, source.Id}
						}) as Minion;
					if (_addToStack)
						stack.AddPlayable(summonEntity);
				}
				else if (stack?.Playables.Count > 0)
				{
					summonEntity = stack.Playables[0] as Minion;
					if (RemoveFromStack) stack.Playables.Remove(summonEntity);
				}

				if (summonEntity == null)
				{
					if (game.Logging)
					{
						object cause = Card != null ? (object)Card : stack?.Playables.Count > 0 ? stack.Playables[0] : null;
						game.Log(LogLevel.WARNING, BlockType.POWER, "SummonTask",
							$"Cannot summon {cause}. Please Check the implementation of {source}.");
					}

					return TaskState.STOP;
				}

				// A minion summoned out of another zone leaves that zone first. The engine's Add never detaches a card from its
				// old zone (docs/PITFALLS.md), so a deck card summoned through the stack stayed listed in the deck as well: it was
				// drawn again as the same entity, with the damage it had taken on the board, and a draw that picks a deck card found
				// it outside the deck (Madam Goya's copy of a Golden Kobold; All You Can Eat).
				if (summonEntity?.Zone != null && summonEntity.Zone != controller.BoardZone)
					Generic.RemoveFromZone(controller, summonEntity);

				int summonPosition = GetPosition(in source, Side, stack?.Number ?? 0, ref alternateCount);

				if (summonPosition > controller.BoardZone.SlotCount)
					summonPosition = controller.BoardZone.SlotCount;

				if (summonEntity.Untouchable)
				{
                    var historyFrom = game.History ? (game.PowerHistory.Full.Count, game.PowerHistory.Last.Count) : default;
					controller.BoardZone.Add(summonEntity, summonPosition);
                    // Unlike the old Untouchable bypass, a refused fold now emits SHOW_ENTITY to reveal the minion.
                    if (game.History && !game.PowerHistory.PublishCreatedInPlay(summonEntity, historyFrom, source?.Id ?? 0))
                        game.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(summonEntity, summonerId: source?.Id ?? 0));
				}
				else
					Generic.SummonBlock.Invoke(game, summonEntity, summonPosition, source);
			}

			return TaskState.COMPLETE;
		}

		public static int GetPosition(in IEntity source, in SummonSide side, in int number, ref int alternateCount)
		{
            BoardObject location = source as BoardObject ?? (source as Enchantment)?.Target as BoardObject;
            if (location != null)
            {
                int position = location.Zone == location.Controller.BoardZone ? location.ZonePosition : location.LastBoardPosition;
                switch (side)
                {
                    case SummonSide.DEFAULT: case SummonSide.SPELL: return -1;
                    case SummonSide.NUMBER: position = number - 1; break;
                    case SummonSide.DEATHRATTLE: position = location.LastBoardPosition; break;
                    case SummonSide.LEFT:
                        if (location.Zone == location.Controller.BoardZone) position++;
                        break; // A retired location's slot advances after each summon there.
                    case SummonSide.RIGHT: if (location.Zone == location.Controller.BoardZone) position++; break;
                    case SummonSide.ALTERNATE:
                        position += alternateCount % 2 == 0 ? -alternateCount / 2 : alternateCount / 2 + 1;
                        alternateCount++;
                        break;
                }
                return Math.Min(position, source.Controller.BoardZone.SlotCount);
            }
			int summonPosition;

			switch (side)
			{
				case SummonSide.SPELL:
					return -1;
				case SummonSide.DEFAULT:
					// 离开牌库也会暂时没有区域。没有死亡位置标签时 LastBoardPosition 读作 0，
					// 不能把它当成死在最左格。只有记录过位置的离场随从才能复用原格。
					if (source is Minion dead && dead.Zone != dead.Controller.BoardZone
						&& dead.NativeTags.ContainsKey(GameTag.TAG_LAST_KNOWN_POSITION_ON_BOARD)
						&& dead.LastBoardPosition >= 0)
						return Math.Min(dead.LastBoardPosition, dead.Controller.BoardZone.SlotCount);
					return -1;
				case SummonSide.LEFT:
					if (source.Zone.Type == Zone.PLAY)
						summonPosition = ((Minion) source).ZonePosition;
					else
						summonPosition = ((Minion) source).LastBoardPosition;
					break;
				case SummonSide.RIGHT:
					if (source.Zone.Type == Zone.PLAY)
						summonPosition = ((Minion) source).ZonePosition + 1;
					else
						summonPosition = ((Minion) source).LastBoardPosition;
					break;
				case SummonSide.DEATHRATTLE:
					// 亡语主还活着时（操纵类「触发亡语不杀死」的路径）衍生物落它右侧一格：实机 20 处可观测召唤全部
					// 落亡语主 N+1（如 BE_017 操纵 TTN_700，TIME_872 落其右侧）；LastBoardPosition 只在死亡结算落值，
					// 活体读作 0 会把衍生物错误地放到最左格。死者照旧复用离场格快照。
					if (source is Minion m)
						summonPosition = m.Zone == m.Controller.BoardZone ? m.ZonePosition + 1 : m.LastBoardPosition;
					else if
						(source is Enchantment e)
					{
						var host = (Minion)e.Target;
						summonPosition = host.Zone == host.Controller.BoardZone ? host.ZonePosition + 1 : host.LastBoardPosition;
					}
					else goto default;
					break;
				case SummonSide.NUMBER:
					summonPosition = number - 1;
					break;
				case SummonSide.ALTERNATE:
					if (alternateCount % 2 == 0)
						summonPosition = ((Minion) source).ZonePosition - alternateCount / 2;
					else
						summonPosition = ((Minion) source).ZonePosition + alternateCount / 2 + 1;
					alternateCount++;
					break;
				default:
					throw new NotImplementedException();
			}

			if (summonPosition > source.Controller.BoardZone.SlotCount)
				summonPosition = source.Controller.BoardZone.SlotCount;

			return summonPosition;
		}
	}

	public class SummonNumberTask : SimpleTask
	{
		private readonly Card _card;
		private readonly bool _op;

		public SummonNumberTask(string cardId, bool opponent)
		{
			_card = Cards.FromId(cardId);
			_op = opponent;
		}


		public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
			in TaskStack stack = null)
		{
			if (_op)
				return new SummonOpTask(_card, stack.Number)
					.Process(in game, in controller, in source, in target, in stack);

			return new SummonTask(card: _card, amount: stack.Number)
				.Process(in game, in controller, in source, in target, in stack);
		}
	}
}
