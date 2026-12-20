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
    /// 奖品掠夺者（DMF_519）：「连击：在本回合中，你每使用一张其他牌，便对一个随从造成 1 点伤害。」
    /// 只有连击时有效果（REQ_TARGET_FOR_COMBO：没连击时不用目标）。结算时本家「本回合用过的牌」里已经算上它自己
    /// （PlayCardBlock 付款后就计数），所以次数是那个数减一。每次是单独的 1 点伤害（圣盾挡掉第一下，剩下的照打），
    /// 目标死了或离开战场就不再打。
    /// </summary>
    internal static class PrizePlunderer
    {
        internal const int DbfId = 61171;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 d39f61a2ef2f）。
        [LeagueCard("DMF_519", 61171, Version = "d39f61a2ef2f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_FOR_COMBO, 0 }, { PlayReq.REQ_MINION_TARGET, 0 } });
            card.Power = new Power { ComboTask = new CustomTask((game, controller, source, target, stack) => {
                var context = new EffectContext(game, controller.Id, source.Id, target?.Id, stack);
                for (int hit = controller.NumCardsPlayedThisTurn - 1; hit > 0; hit--)
                {
                    if (!(target is Minion minion) || minion.Zone != minion.Controller.BoardZone || minion.IsDead) break;
                    context.Damage(minion.Id, 1);
                }
            }) };
        }
    }
}
