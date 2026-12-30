// 迪菲亚炸鱼手（DED_007）：战吼随机轰敌人，己方野兽数加段。
using SabberStoneCore.Enchants;
// 挂钩点：单卡 PowerTask（CustomTask），随机候选与死亡过滤见 Blast 内注释。
using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 迪菲亚炸鱼手（DED_007，dbf 65601）：5 费 3/2 的猎人普通随从，亡灵/海盗。
    /// 卡面文本「战吼： 随机对一个敌人造成2点伤害。每有一只你的野兽，重复一次。」
    /// 页面机制口径（Hearthstone Wiki 对应卡页已读，无 Rulings 节，机制标签 Battlecry/Deal damage/Beast-related/Random）：
    /// 伤害段数在战吼结算时数一次己方场上野兽（IsRace，融合怪的「全部随从类型」算野兽），本体是亡灵/海盗不给自己加段；
    /// 每段独立随机选一个还活着的敌人（随从或英雄），OnRandomHappened 记一笔随机；段与段之间已死的候选
    /// （ToBeDestroyed）不再入选，死亡结算走战吼后的统一清理。卡面文本以卡表行（enUS）为准。
    /// </summary>
    internal static class DefiasBlastfisher
    {
        [LeagueCard("DED_007", 65601, Version = "2c5e1acfca0d")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Blast) };
        }

        private static void Blast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var foe = controller.Opponent;
            int hits = controller.BoardZone.Count(m => !m.IsSilenced && !m.ToBeDestroyed && m.Card.IsRace(Race.BEAST)) + 1;
            for (int i = 0; i < hits && game.State != State.COMPLETE; i++)
            {
                var enemies = foe.BoardZone.Where(m => !m.ToBeDestroyed).Cast<ICharacter>().Append(foe.Hero).ToArray();
                if (enemies.Length == 0) return;
                ICharacter victim = enemies[game.Random.Next(enemies.Length)];
                if (enemies.Length > 1) game.OnRandomHappened(true);
                Generic.DamageCharFunc.Invoke((IPlayable)source, victim, 2, false);
            }
        }
    }
}
