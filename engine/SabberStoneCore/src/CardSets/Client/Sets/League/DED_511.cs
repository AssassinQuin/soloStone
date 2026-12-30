// 吸盘钩手（DED_511）：4 费 3/6 萨满随从，你的回合结束时把你的武器变形为费用高 (1) 点的武器。
using SabberStoneCore.Enchants;
// 挂钩点：Power.Trigger 的回合结束触发；变形走 WeaponTask 的装武器同一条路（激活武器自己的光环/触发再
// Hero.AddWeapon 换装，旧武器随之进墓地），随机池走 Cards.RandomPool 费用桶 + game.OnRandomHappened。
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 吸盘钩手（DED_511，dbf 65655）：4 费 3/6 萨满稀有随从，「在你的回合结束时，将你的武器变形成为
    /// 法力值消耗增加（1）点的武器。」。
    /// 规则出处：wiki 缓存（private/wiki-cache/DED_511.txt）只有 infobox——Transform、Cost-related、
    /// Random、Cost-listing；wiki 页本次只取回版式错误（无卡面小节），无 Rulings，按卡面文本实现。
    /// 读法：费用按变形前武器的印刷费用算桶（TransformMinionTask 的 p.Card.Cost + CostChange 同一条口径），
    /// 池是随机池里全部已实现的该费用武器；没有该费用武器时武器原样留着；新武器是满耐久的新实体，
    /// 换装即旧武器离场（Hero.AddWeapon 的 RemoveWeapon 一条路）。
    /// </summary>
    internal static class Suckerhook
    {
        [LeagueCard("DED_511", 65655, Version = "35391cd78cd4")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power
            {
                Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new CustomTask(UpgradeWeapon) }
            };
        }

        // 回合结束的武器变形：印刷费用 +1 的费用桶里随机挑一把，激活它自己的光环/触发再装上。
        private static void UpgradeWeapon(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var weapon = controller.Hero.Weapon;
            if (weapon == null) return;
            int cost = weapon.Card.Cost + 1;
            Card[] pool = Cards.RandomPool(game, PoolDestination.Transform, source).All
                .Where(c => c.Type == CardType.WEAPON && c.Cost == cost && c.Implemented).ToArray();
            if (pool.Length == 0) return;
            Card pick = pool[game.Random.Next(pool.Length)];
            game.OnRandomHappened(true);
            var fresh = Entity.FromCard(controller, pick) as Weapon;
            if (fresh == null) return;
            fresh.Card.Power?.Aura?.Activate(fresh);
            fresh.Card.Power?.Trigger?.Activate(fresh);
            controller.Hero.AddWeapon(fresh);
        }
    }
}
