// 隐形力场（TTN_920t6）单卡行为文件：1 费法术，友方随从 +3 攻击并获得潜行直到你的下个回合。
// 挂钩点：LeagueCardAttribute 自动登记（facts 行 97691）；本体天才米米尔隆（TTN_920）随机获取它。
using System.Collections.Generic;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>隐形力场（TTN_920t6）：1 费法术，指定一个友方随从：+3 攻击（永久，附魔 TTN_920e1），
    /// 潜行到你的下个回合（附魔 TTN_920t6e1，下回合开始撤）。</summary>
    internal static class MimironsCloakfield
    {
        [LeagueCard("TTN_920t6", 97691, Version = "97f4f426c748")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(Cloak) };
            // 目标需求（卡表行不导出 reqs）：限友方随从（SetPlayRequirements 的派生口径与构造器传参一致）。
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 }
            });
        }

        private static void Cloak(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Minion minion)) return;
            var source = (IPlayable)s;
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_920e1"), source, minion);
            Generic.AddEnchantmentBlock(g, Cards.FromId("TTN_920t6e1"), source, minion);
        }
    }
}
