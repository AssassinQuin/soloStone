using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Tasks;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 侏儒飞行员诺莉亚（TOY_100，dbf 109169）：6 费 4/2 的中立传说随从。卡表文本「突袭。同时对其攻击目标相邻的随从造成伤害。
    /// 亡语：对所有敌人造成2点伤害。」
    /// 规则出处（Hearthstone Wiki 的 Gnomelia, S.A.F.E. Pilot 页，2026-12-14 下载原页读过）：卡面「Rush. Also damages minions
    /// next to whomever this attacks. Deathrattle: Deal 2 damage to all enemies.」；补丁记录里没有卡面改动；页面没有备注一节。
    /// 突袭在定义标签里；AFTER_ATTACK（TriggerSource.SELF）对攻击目标两侧的随从各打一次伤害。
    /// 读法（卡面没有写数额，页面也没有备注）：打的是本随从的攻击力那么多的伤害——「同时造成伤害」和本身的攻击一起算。
    /// 近似：被攻击的目标当场被打死时，攻击结算后它的位置已经空了，两侧随从按死后的棋盘读（伤害落点和真实游戏可能差一位）；
    /// 目标还活着时（大多数情形）和真实游戏一致。
    /// 亡语是对全部敌人（含英雄）各 2 点（DamageTask 的 ENEMIES）。
    /// </summary>
    internal static class GnomeliaSafePilot
    {
        internal const int DbfId = 109169;

        [LeagueCard("TOY_100", DbfId, Version = "27939c396a19")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.SELF,
                    // 被打目标走 AfterAttackRules（stack.Number1，事件本身只有攻击者）；飞溅在攻击结算完之后跑。
                    SingleTask = AfterAttackRules.Register(DbfId, new CustomTask((game, controller, source, target, stack) => {
                        if (game.IdEntityDic[stack.Number1] is not Minion slain) return;
                        if (slain.Zone != slain.Controller.BoardZone) return;
                        var board = slain.Controller.BoardZone;
                        int position = slain.ZonePosition;
                        var context = new EffectContext(game, controller.Id, source.Id, slain.Id, stack);
                        foreach (Minion neighbor in new[] { board.FirstOrDefault(m => m.ZonePosition == position - 1),
                                                 board.FirstOrDefault(m => m.ZonePosition == position + 1) })
                            if (neighbor != null)
                                context.Damage(neighbor.Id, ((Minion)source).AttackDamage);
                    }))
                },
                DeathrattleTask = new DamageTask(2, EntityType.ENEMIES)
            };
        }
    }
}
