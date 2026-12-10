using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.DRG
{
    /// <summary>
    /// 狗头人黏指（DRG_082，中立 5 费 4/4）：「战吼：偷走对手的武器。」
    /// 照 ControlTask 的换主模式：摘下（ClearWeapon，不走 RemoveWeapon 的亡语/坟场路径）→
    /// 翻 Controller 和 CONTROLLER 标签 → AddWeapon 装到自己英雄上。同一个实体，耐久照搬；
    /// 摘下时临时挂 KEEP_ENCHANTMENTS，让武器上的附魔跟着走（ClearWeapon 自带的保留开关）。
    /// 对面没武器：直接返回，战吼空过。
    /// </summary>
    internal static class KoboldStickyfinger
    {
        internal const int DbfId = 55432;

        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask(StealWeapon) };
        }

        private static void StealWeapon(Game game, Controller controller, IEntity source, IPlayable target,
            TaskStack stack)
        {
            var victim = controller.Opponent.Hero;
            var weapon = victim.Weapon;
            if (weapon == null) return;
            int keep = weapon[GameTag.KEEP_ENCHANTMENTS];
            weapon[GameTag.KEEP_ENCHANTMENTS] = 1;
            victim.ClearWeapon();
            weapon[GameTag.KEEP_ENCHANTMENTS] = keep;
            weapon.Controller = controller;
            weapon[GameTag.CONTROLLER] = controller.PlayerId;
            controller.Hero.AddWeapon(weapon);
        }
    }
}
