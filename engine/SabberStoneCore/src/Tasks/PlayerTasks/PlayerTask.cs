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
using System.Text;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Tasks.PlayerTasks
{
	public enum PlayerTaskType
	{
		CHOOSE, CONCEDE, END_TURN, HERO_ATTACK, HERO_POWER, MINION_ATTACK, PLAY_CARD, TRADE_CARD, PREPARE_CARD, ACTIVATE_LOCATION = 9, ACTIVATE_OLD_GOD = 10,
		// 在手里对一张牌做一个动作（熔锻）。加新的手牌动作不再加任务种类，只加 Actions/HandActionRules 里的种类。
		HAND_ACTION = 11,
		// 用泰坦的一个技能（代替攻击），一个技能一个任务。排在枚举末尾：录好的对局存的是编号，不能重排。
		TITAN = 12,
		// 发射星舰（Actions/StarshipRules），一回合至多几次没有限制、一次 5 费。同样排在末尾，编号不能重排。
		LAUNCH_STARSHIP = 13
	}

	//[DebuggerTypeProxy(typeof(PlayerTaskDebuggerProxy))]
	public abstract class PlayerTask
	{
		//public TaskState State { get; set; } = TaskState.READY;
		public PlayerTaskType PlayerTaskType { get; set; }
		public Game Game { get; set; }

		public Controller Controller { get; set; }
		public IPlayable Source { get; set; }
		public IPlayable ActionTarget { get; set; }
        public ICharacter Target { get => ActionTarget as ICharacter; set => ActionTarget = value; }
		public int ChooseOne { get; set; }
		public bool SkipPrePhase { get; set; }

		//public List<Game> Splits { get; set; } = new List<Game>();
		//public IEnumerable<IEnumerable<IPlayable>> Sets { get; set; }

		public bool HasSource => Source != null;
		public bool HasTarget => ActionTarget != null;

		public virtual List<PlayerTask> Build(in Game game, in Controller controller, in IPlayable source, in ICharacter target)
		{
			Game = game;
			Controller = controller;
			Source = source;
			Target = target;
			return new List<PlayerTask> { this };
		}

		public abstract bool Process();

		public abstract string FullPrint();

		//public void ResetState()
		//{
		//	State = TaskState.READY;
		//}

		public override string ToString()
		{
			StringBuilder sb = new StringBuilder();
			switch (this)
			{
				case ChooseTask choose:
					sb.Append("[CHOOSE]");
					foreach (int choice in choose.Choices)
						sb.Append($" {Game.IdEntityDic[choice].Card.Name}");
					break;
				case ConcedeTask _:
					sb.Append("[CONCEDE]");
					break;
				case EndTurnTask _:
					sb.Append("[END_TURN]");
					break;
				case HeroAttackTask _:
					sb.Append($"[ATTACK] {Controller.Hero} => {Target}");
					break;
				case HeroPowerTask _:
					sb.Append($"[HEROPOWER]{Controller.Hero.HeroPower}");
					if (Target != null)
						sb.Append($" => {Target}");
					break;
				case MinionAttackTask minionAttack:
					sb.Append($"[ATTACK] {minionAttack.Source} => {minionAttack.Target}");
					break;
				case PlayCardTask playCard:
					sb.Append($"[PLAY_CARD] {playCard.Source}");
					if (playCard.Target != null)
						sb.Append($" => {playCard.Target}");
					if (playCard.Source.Card.Type == Enums.CardType.MINION)
						sb.Append($"(Pos {playCard.ZonePosition})");
					if (playCard.ChooseOne > 0)
						sb.Append($"(Opt {playCard.ChooseOne}");
					break;
                case ActivateLocationTask activation:
                    sb.Append($"[ACTIVATE_LOCATION] {activation.Source} => {activation.ActionTarget}");
                    break;
                case PrepareCardTask prepare:
                    sb.Append($"[PREPARE_CARD] {prepare.Source}");
                    break;
				case TradeCardTask tradeCard:
					sb.Append($"[TRADE_CARD] {tradeCard.Source}");
					break;
				case HandActionTask handAction:
					sb.Append($"[HAND_ACTION] {handAction.Source}");
					break;
				case TitanTask titan:
					sb.Append($"[TITAN] {titan.Source} uses {titan.Ability.Id}");
					if (titan.Target != null)
						sb.Append($" => {titan.Target}");
					break;
				default:
					throw new ArgumentOutOfRangeException();
			}

			sb.Append($"[P{Controller.PlayerId}]");

			return sb.ToString();
		}
	}
}
