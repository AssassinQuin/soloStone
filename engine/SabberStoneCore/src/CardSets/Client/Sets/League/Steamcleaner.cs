using SabberStoneCore.Enchants;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 蒸汽清洁器（REV_946，dbf 78079）：5 费 3/4 机械。
    /// 「战吼：摧毁双方玩家牌库中所有套牌之外的牌。」
    /// 「套牌之外」按创建者认：对局里生成出来的牌都带着创建者记号（CREATOR 或 DISPLAYED_CREATOR），
    /// 开局就在牌库里的牌没有。被弹回牌库的原有牌没有创建者记号，会留下来——和游戏里
    /// 「对局开始时不在牌库」的判定略有出入，取近似。销毁走 Generic.DestroyCardBlock，
    /// 被销毁的牌自己的「被销毁」效果当场结算（比如炉底燃料抽 2）。
    /// </summary>
    internal static class Steamcleaner
    {
        internal const int DbfId = 78079;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask(Clean) };
        }

        private static void Clean(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var ctx = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
            foreach (Controller owner in new[] { controller, controller.Opponent })
                foreach (IPlayable card in owner.DeckZone
                    .Where(p => p[GameTag.CREATOR] != 0 || p[GameTag.DISPLAYED_CREATOR] != 0).ToArray())
                    Generic.DestroyCardBlock(owner, card);
        }
    }
}
