// “赤烟”腾武（DMF_071）：战吼把友方随从收回来并本回合降费到 1。
using SabberStoneCore.Enchants;
// 挂钩点：单卡 PowerTask（CustomTask）+ SetPlayRequirements 目标要求；回手走 Generic.ReturnToHandBlock，
// 回合内降费走 CostRules.SetCostThisTurn。
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// “赤烟”腾武（DMF_071，dbf 61635）：2 费 3/2 的盗贼传说随从。
    /// 卡面文本「战吼：将一个友方随从移回你的手牌，在本回合中，其法力值消耗为（1）点。」
    /// 页面机制口径（Hearthstone Wiki 对应卡页已读，无 Rulings 节，机制标签 Battlecry/Modify cost/Return to hand/
    /// Set attribute）：目标限友方随从；手牌满时回手目标进坟场（ReturnToHandBlock 返回 false 的既有口径），
    /// 进坟场的牌不降费；降费是回合内效果（CostRules.SetCostThisTurn，回合末 ExpireTurn 清掉，下回合恢复原费）。
    /// 目标合法性在牌面声明（REQ_TARGET_TO_PLAY/REQ_MINION_TARGET/REQ_FRIENDLY_TARGET），结算处再守一次
    /// 「还在己方场上且未待毁」，防止战吼排队期间目标先死。卡面文本以卡表行（enUS）为准。
    /// </summary>
    internal static class TenwuoftheRedSmoke
    {
        [LeagueCard("DMF_071", 61635, Version = "2646f04a90f0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 },
                { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_FRIENDLY_TARGET, 0 }
            });
            card.Power = new Power { PowerTask = new CustomTask(Redeploy) };
        }

        private static void Redeploy(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(target is Minion minion) || minion.Zone != controller.BoardZone || minion.ToBeDestroyed) return;
            if (!Generic.ReturnToHandBlock.Invoke(controller, minion)) return;
            CostRules.SetCostThisTurn(minion, 1);
        }
    }
}
