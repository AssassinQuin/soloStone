using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    internal static partial class YoggSaronUnleashed
    {

        // 诱引狂乱（YOG_516t2，dbf 101036）：「强制每个敌方随从攻击一个随机的敌方随从。」照狂乱的强制攻击写法：
        // 逐个随从（先拍快照，死在半路的跳过）从我这边随机挑一个防守者，AttackTask 结算；我这边没有随从就没有
        // 可攻击的，什么都不发生。被强制的尤格类泰坦照普通随从打这一架（引擎的强制战斗不花它的动作数）。
        [LeagueCard("YOG_516t2", 101036, Version = "b6d9e9afc2ff")]
        internal static void ConfigureInsanity(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                foreach (var enemy in c.Opponent.BoardZone.Interactable.ToArray())
                {
                    if (enemy.Zone != c.Opponent.BoardZone || enemy.IsDead) continue;
                    var defenders = c.BoardZone.Interactable.Where(m => !m.IsDead).ToArray();
                    if (defenders.Length == 0) return;
                    var defender = defenders[g.Random.Next(defenders.Length)];
                    g.OnRandomHappened(true);
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(g, enemy.Controller, enemy, defender, k);
                }
            }) };
        }
    }
}
