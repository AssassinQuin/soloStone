using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Actions;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 屠戮者奥格拉（REV_934，dbf 77313）：6 费 3/7 的战士传说随从。
    /// 「战吼：每有一个受伤的随从，便获得+1/+1，然后攻击所有敌人。」
    /// 规则出处（Hearthstone Wiki 的 Decimator Olgra 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现。「受伤的随从」数两边场上的全部随从（Damage &gt; 0），她自己刚进场是满血不算；
    /// 每 一个 挂一次嗜血渴望（REV_934e，dbf 87082，+1/+1 的数值附魔），先加完再开打。
    /// 「攻击所有敌人」照迷失者塞尔杜林（WW_815）的写法：逐个攻击对手场上的随从和英雄
    /// （强制攻击，跳过召唤失调和嘲讽的前置校验）；她自己死了就收住，剩下的敌人不再打。
    /// </summary>
    internal static class DecimatorOlgra
    {
        internal const int DbfId = 77313;
        internal const int EnchantDbfId = 87082;    // REV_934e
        private const string EnchantId = "REV_934e";

        [LeagueCard("REV_934", DbfId, Version = "596f87259780")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                if (!(source is Minion body)) return;
                // 「每有一个受伤的随从」：两边场上 Damage > 0 的随从，加完攻击才开打。
                int count = controller.BoardZone.Concat(controller.Opponent.BoardZone).Count(m => m.Damage > 0);
                for (int i = 0; i < count; i++)
                    Generic.AddEnchantmentBlock(game, Cards.FromId(EnchantId), (IPlayable)source, body);
                var enemies = controller.Opponent.BoardZone.Interactable.Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).ToArray();
                foreach (var enemy in enemies)
                {
                    if (body.IsDead || body.Zone != controller.BoardZone || body.Untouchable) return;
                    if (enemy.IsDead || (enemy is Minion minion && minion.Zone != controller.Opponent.BoardZone)) continue;
                    new AttackTask(EntityType.SOURCE, EntityType.TARGET).Process(game, controller, body, enemy);
                }
            }) };
        }

        // 嗜血渴望（REV_934e，dbf 87082）：「Increased stats.」每个受伤随从挂一次的 +1/+1 数值附魔。
        [LeagueCard(EnchantId, EnchantDbfId, Version = "1eaafb339042")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1)) };
        }
    }
}
