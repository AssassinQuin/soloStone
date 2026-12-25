using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 食人魔帮骑手（WW_419，dbf 101550）：4 费 3/6 中立稀有随从。卡表文本「突袭。攻击时有50%几率改为使你的英雄在本回合中获得+3攻击力。」
    /// 规则出处（Hearthstone Wiki 的 Forgetful 页，2026-12-25 读过原页）：「Though forgetful effects don't always
    /// necessarily redirect the attack. Some cards, such as Ogre-Gang Rider, have different 50/50 effects during
    /// attacks.」——卡表带的 FORGETFUL（tag 389）在骑手上不是「打错敌人」，就是这次 50/50 本身。攻击宣言后
    /// 50% 照常打，50% 取消这次攻击、给英雄 +3 攻击（只到回合结束；Chronikar 的
    /// Effects.Attack_N(3).ApplyTo(hero, oneTurnEffect) 同一条路）。被取消的那次不消耗攻击次数
    /// （Attack.cs 的取消分支不动 NumAttacksThisTurn），突袭的当回合攻击权还在。
    /// </summary>
    internal static class OgreGangRider
    {
        [LeagueCard("WW_419", 101550, Version = "dc5cdd5314e7")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK) {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (source == null || source.Zone?.Type != Zone.PLAY) return;
                    game.OnRandomHappened(true);
                    if (game.Random.Next(2) == 0) return;
                    // 先加攻再取消攻击：被打断的这次不发生，英雄拿到本回合的 +3。
                    Effects.Attack_N(3).ApplyTo(controller.Hero, true);
                    source[DeathContextRules.CancelAttack] = 1;
                })
            } };
        }
    }
}
