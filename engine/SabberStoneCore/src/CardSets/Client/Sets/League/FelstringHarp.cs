using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 邪弦琴（ETC_084，dbf 90996，0/3 武器）：「每当你的英雄即将在你的回合受到伤害，改为恢复 #2 点
    /// 生命值。失去 1 点耐久度。」挂在英雄的 PreDamage 触发上（武器装备时激活，卸下随失效）：
    /// 护甲先吃掉的伤害不算「受到伤害」（这时的 EventNumber 是 0），剩下的生命值伤害拦下来改成
    /// 恢复 2 点，武器失去 1 点耐久（耐久到 0 时 Weapon.Damage 自己标 ToBeDestroyed，随后的死亡结算换掉它）。
    /// 近似点：护甲不足以吃完全部伤害时，拦下的是护甲之后的生命值伤害，护甲本身照扣；文本没有写护甲的算法。
    /// </summary>
    internal static class FelstringHarp
    {
        internal const int DbfId = 90996;

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 84903fa5035f）。
        [LeagueCard("ETC_084", 90996, Version = "84903fa5035f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.PREDAMAGE) {
                TriggerSource = TriggerSource.HERO,
                FastExecution = true,
                SingleTask = new CustomTask(Intercept) } };
        }

        private static void Intercept(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var data = game.CurrentEventData;
            if (data == null || data.EventNumber <= 0 || game.CurrentPlayer != controller) return;
            if (!(source is Weapon weapon) || weapon != controller.Hero.Weapon || weapon.Durability <= 0) return;
            data.EventNumber = 0;
            new HealTask(2, EntityType.HERO).Process(game, controller, weapon, null, stack);
            weapon.Damage++;
        }
    }
}
