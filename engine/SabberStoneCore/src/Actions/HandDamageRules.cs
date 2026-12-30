// 手牌伤害在离手前结算，不进入战场伤害、弃牌或销毁流程。
using System.Linq;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    internal static class HandDamageRules
    {
        /// <summary>扣减仍在手中的随从生命，致死时只移动实体。</summary>
        internal static void Hit(Minion target, int amount)
        {
            var owner = target.Controller;
            if (amount <= 0 || target.Zone != owner.HandZone || !owner.HandZone.Contains(target)) return;
            // https://hearthstone.wiki.gg/wiki/Gunslinger_Kurtrus 的 Notes 说明圣盾不挡枪，致死不触发销毁。
            target.WoundInHand(amount);
            if (target.Health <= 0)
                owner.GraveyardZone.Add(owner.HandZone.Remove(target));
        }
    }
}
