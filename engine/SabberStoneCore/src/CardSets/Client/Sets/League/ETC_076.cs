using System.Collections.Generic;
using SabberStoneCore.Actions;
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
    /// 街舞起跳（ETC_076）：「将一个友方随从移回你的手牌。召唤一个具有其属性值和突袭的舞者。」
    /// 先记下目标结算时的攻击和生命，再走引擎的移回手牌块（手牌满时它进墓地），然后召唤舞者 ETC_076t
    /// （1/1 突袭，数值来自卡表），把它的属性值写成记下的两个数。舞者是另起的一个实体，不继承目标的其他效果。
    /// </summary>
    internal static class Breakdance
    {
        internal const int DbfId = 90591;
        internal const string DancerId = "ETC_076t";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 e928d419449b）。
        [LeagueCard("ETC_076", 90591, Version = "e928d419449b")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 } });
            card.Power = new Power { PowerTask = new CustomTask(Swap) };
        }

        private static void Swap(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Zone != controller.BoardZone || minion.ToBeDestroyed) return;
            int attack = minion.AttackDamage, health = minion.Health;
            int position = minion.ZonePosition;
            Generic.ReturnToHandBlock.Invoke(controller, minion);
            // 舞者落在被移回的原随从那一格（零售：2026-12-20 的重演库 12_12_10_50_39-08 第 39 步、
            // 19_10_50_36-03 第 50 步——目标在中间时舞者就在原位，其余随从不挪），不是场尾。
            int dancer = new EffectContext(game, controller.Id, source.Id, stack: stack).Summon(DancerId, position);
            if (dancer == 0) return;
            var body = (Minion)game.IdEntityDic[dancer];
            body.AttackDamage = attack;
            body.BaseHealth = health;
        }
    }
}
