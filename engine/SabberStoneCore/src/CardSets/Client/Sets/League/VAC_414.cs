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
    /// 炽热火炭（VAC_414，dbf 106640）：3 费火焰法术（牧师，度假岛）。「对所有敌人造成$2点伤害。
    /// 如果你的英雄在本回合受到过伤害，再造成$1点。」
    /// 「本回合受到过伤害」读引擎的 Hero.DamageTakenThisTurn（熔火恶犬 FrenziedFelwing、
    /// 恢复药水 GDB_125 同一条通道；Character.TakeDamage 记的是伤害总量，护甲吸掉的那份也算）：
    /// 大于 0 时一次 3 点、否则 2 点，一个 DamageTask(ENEMIES) 落下（打全部敌方角色，死亡随伤害结算），
    /// $ 数吃法强（spellDmg: true，写法同麦芽岩浆 MaltedMagma）。
    /// 规则来源：hearthstone.wiki.gg 的 Hot Coals 词条（2026-12-20 读取）：卡面之外没有
    /// Rulings/Notes 节，只有补丁记录（31.2.0 修「第一波伤害后不结算死亡」——引擎的 DamageTask
    /// 本来就随伤害结算死亡）。
    /// </summary>
    internal static class HotCoals
    {
        [LeagueCard("VAC_414", 106640, Version = "58a7012954ea")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
            {
                int amount = c.Hero.DamageTakenThisTurn > 0 ? 3 : 2;
                new DamageTask(amount, EntityType.ENEMIES, true).Process(g, c, s, t, stack);
            }) };
        }
    }
}
