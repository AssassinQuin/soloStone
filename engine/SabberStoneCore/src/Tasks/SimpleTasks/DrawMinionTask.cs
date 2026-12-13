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
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.SimpleTasks
{
	public class DrawMinionTask : SimpleTask
	{
		private readonly Race _race;
		private readonly int _amount;
		private readonly bool _addToStack;
		private readonly bool _lowestCost;

		public DrawMinionTask(Race race, int amount, bool addToStack)
		{
			_race = race;
			_amount = amount;
			_addToStack = addToStack;
		}

		public DrawMinionTask(bool lowestCost, int amount, bool addToStack)
		{
			_lowestCost = lowestCost;
			_amount = amount;
			_addToStack = addToStack;
		}

		public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
			in TaskStack stack = null)
		{
			var deck = controller.DeckZone.GetSpan();

			if (deck.Length == 0)
				return TaskState.STOP;

			List<int> indices = new List<int>();
			bool addToStack = _addToStack;
			//int count = 0;
			if (addToStack)
				stack.Playables = new List<IPlayable>(_amount);

			if (_lowestCost)
			{
				int minVal = int.MaxValue;
				for (int i = 0; i < deck.Length; i++)
				{
					if (deck[i].Card.Type != CardType.MINION) continue;

					int cost = deck[i].Cost;
					if (cost < minVal)
					{
						minVal = deck[i].Cost;
						indices.Clear();
						indices.Add(i);
					}
					else if (cost == minVal)
					{
						indices.Add(i);
					}
				}
			}
			else if (_race != Race.INVALID)
			{
				Race race = _race;
				for (int i = 0; i < deck.Length; i++)
				{
					if (deck[i].Card.IsRace(race))
						indices.Add(i);
				}
			}
			else
			{
				for (int i = 0; i < deck.Length; i++)
				{
					if (deck[i].Card.Type == CardType.MINION)
						indices.Add(i);
				}
			}

			// 先定下抽哪几张，再一张张按实体抽：每抽一张都会跑「抽到时」的效果（TLC_513t2 抽到时召唤自己并补抽一张），
			// 牌库的位置就变了，按开始时的位置去抽第二张会越界（2026-12-13 的 39,060 局里 2 局死在 DAL_752）。随机数的调用次序没有变。
			// 近似：定下的那张已经被补抽走了，这一张就不抽了（没有找到写明这时该不该另挑一张的出处）。
			var chosen = new List<IPlayable>(_amount);
			if (indices.Count <= _amount)
				for (int i = indices.Count - 1; i >= 0; i--)
					chosen.Add(deck[indices[i]]);
			else if (_amount == 1)
				chosen.Add(deck[indices[game.Random.Next(indices.Count)]]);
			else
			{
				int amountLeft = _amount;
				int total = indices.Count;
				Util.DeepCloneableRandom rnd = game.Random;
				game.OnRandomHappened(true);

				for (int i = indices.Count - 1; i >= 0; i--)
				{
					double p = (double)amountLeft / total;

					if (rnd.NextDouble() < p)
					{
						chosen.Add(deck[indices[i]]);
						if (--amountLeft == 0)
							break;
						total--;
					}
					else
						total--;
				}
			}

			foreach (IPlayable card in chosen)
			{
				if (card.Zone != controller.DeckZone) continue;
				if (addToStack)
					stack.Playables.Add(card);
				Generic.DrawFromDeck(controller, card);
			}

			return TaskState.COMPLETE;
		}

	}
}
