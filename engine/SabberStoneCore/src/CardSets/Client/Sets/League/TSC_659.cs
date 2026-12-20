using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 海沟追猎者（TSC_659，dbf 74672）：9 费 8/9 的战士史诗野兽随从。
    /// 「战吼：随机攻击三个不同的敌人。」
    /// 规则出处（Hearthstone Wiki 的 Trenchstalker 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现。「敌人」是对手场上的随从和英雄；先用对局的随机源从敌人里抽出最多三个
    /// 不同的（不到三个就全打），再逐个强制攻击（写法同战刃挑战者一族，跳过召唤失调和嘲讽的
    /// 前置校验，嘲讥不拦随机目标）；她自己死了就收住，剩下的目标不再打。
    /// </summary>
    internal static class Trenchstalker
    {
        internal const int DbfId = 74672;

        [LeagueCard("TSC_659", DbfId, Version = "d8b28963859d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(source is Minion body)) return;
                var enemies = controller.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).ToList();
                var picked = new List<ICharacter>();
                while (picked.Count < 3 && enemies.Count > 0)
                {
                    int i = game.Random.Next(enemies.Count);
                    picked.Add(enemies[i]);
                    enemies.RemoveAt(i);
                }
                game.OnRandomHappened(true);
                foreach (var enemy in picked)
                {
                    if (body.IsDead || body.Zone != controller.BoardZone || body.Untouchable) return;
                    if (enemy.IsDead || (enemy is Minion minion && minion.Zone != controller.Opponent.BoardZone)) continue;
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, body, enemy);
                }
            }) };
        }
    }
}
