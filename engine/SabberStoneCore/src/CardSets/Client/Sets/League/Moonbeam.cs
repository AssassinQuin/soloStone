using System.Collections.Generic;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 月光射线（TID_001）：「对一个敌人造成 $1 点伤害两次。」要一个敌人目标（出牌条件同横扫 CS2_012）。
    /// 两下是先后两次伤害，各吃法强：第一下打掉圣盾后第二下照打；第一下把目标打死了，第二下没有目标，不再打。
    /// </summary>
    internal static class Moonbeam
    {
        internal const int DbfId = 76117;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 3357ce6dca29）。
        [LeagueCard("TID_001", 76117, Version = "3357ce6dca29")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_ENEMY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask(Beam) };
        }

        private static void Beam(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is ICharacter enemy) || enemy.ToBeDestroyed) return;
            var context = new EffectContext(game, controller.Id, source.Id, enemy.Id, stack);
            context.Damage(enemy.Id, 1, spellDamage: true);
            if (!enemy.ToBeDestroyed) context.Damage(enemy.Id, 1, spellDamage: true);
        }
    }
}
