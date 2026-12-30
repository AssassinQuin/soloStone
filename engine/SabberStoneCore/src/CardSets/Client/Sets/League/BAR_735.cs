// 泽瑞拉（BAR_735）：战吼按本回合恢复量对全部敌方随从结算伤害；数值读 Actions/HealingRules 的本回合恢复账。
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 泽瑞拉（BAR_735，dbf 63188）：4 费 4/4 牧师传奇随从。
    /// 卡面文本「战吼：在本回合中，如果你恢复过生命值，则对所有敌方随从造成等量的伤害。」
    /// 规则出处（Hearthstone Wiki 的 Xyrella 页，下载原页读过）：页面无 Rulings/Notes，
    /// refTags（Area of effect / Healing-related / This turn）确认「本回合恢复量 → 全部敌方随从」。按卡面文本实现。
    /// 读法：条件与数值都读引擎 HealingRules 的本回合恢复账（RestorationTurn/RestorationAmount，
    /// 31285/31286，IsInternalTag 声明的私有段——公开面 RestoredHealthThisTurn 只有 bool，量没有 getter，
    /// 这里按同一读法取数，数值漂移由 proof 的「恢复多少打多少」场景闸住）。恢复量是实际恢复量
    /// （超量治疗不计，RecordHealing 记 Min(Damage, heal)）；多段治疗累加。伤害给全部敌方随从
    /// （EntityType.OP_MINIONS），只伤随从、不碰英雄。
    /// </summary>
    internal static class Xyrella
    {
        [LeagueCard("BAR_735", 63188, Version = "1461b3d037a4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 排除出 Legacy 随机池不需要写：Cards.cs 的随机池过滤已按 LeagueFacts.IsLeagueAdded 排掉新增卡
            // （ExcludeFromLegacyRandomPools 是只读计算属性，骨架模板赋值过它，CS0200）。
            card.Power = new Power
            {
                PowerTask = new CustomTask((game, controller, source, target, stack) => {
                    int amount = RestoredHealthAmountThisTurn(controller);
                    if (amount <= 0) return;
                    new DamageTask(amount, EntityType.OP_MINIONS).Process(game, controller, source, target, stack);
                })
            };
        }

        // 本回合实际恢复的总量：读法与 HealingRules.RestoredHealthThisTurn 同一条账（turn 戳 + 量段），
        // 只是返回量。漂移被 proof 钉住。
        private static int RestoredHealthAmountThisTurn(Controller owner) =>
            owner[(GameTag)31285] == owner.Game.Turn + 1 && owner[(GameTag)31286] > 0 ? owner[(GameTag)31286] : 0;
    }
}
