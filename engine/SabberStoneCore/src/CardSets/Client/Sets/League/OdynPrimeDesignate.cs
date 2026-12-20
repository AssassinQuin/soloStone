using SabberStoneCore.Actions;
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
    /// 首席管理官奥丁（TTN_811，dbf 97061）：8 费 8/8。「战吼：在本局对战的剩余时间内，
    /// 在你的英雄获得护甲值后，还会在当回合获得等量的攻击力。」
    /// 战吼给自己挂一张常驻附魔 TTN_811e（写法同深岩矿工布莱恩：附魔在玩家身上，本随从离场也还在）。
    /// 附魔带着两个触发：ARMOR（引擎在 Character.GainArmor 里发这个事件，事件数值就是这次得的护甲，
    /// 只在正数时结算——失去护甲不算“获得”）把这次的攻击力累计在附魔上（NUM_1）并记下回合号（NUM_2），
    /// 直接加到英雄的攻击力属性上（Character.AttackDamage；英雄的光照通道 AuraEffects 的 ATK 对英雄
    /// 不累计，索引器对非随从恒读 0，所以走属性）；TURN_END（双方回合结束都看）在“这份攻击是本回合
    /// 给的”时清掉，正好是“当回合”——对手回合里得的护甲到对手回合结束才过期。
    /// 加减都从英雄的攻击力属性走：加的时候扣掉武器那一份（武器攻击是 Hero.AttackDamage 在基础值上
    /// 另加的，直接加会双算），减的时候武器那一份跟着读出来的值走，不用另算。
    /// TTN_811e1（卡表里的“The Best Offense...”）只是游戏里的展示附魔，这里没有用它，不定义。
    /// </summary>
    internal static class OdynPrimeDesignate
    {
        internal const int DbfId = 97061;
        internal const int EnchantDbfId = 100872;
        internal const string EnchantId = "TTN_811e";

        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 ce6a23b341c0）。
        [LeagueCard("TTN_811", 97061, Version = "ce6a23b341c0")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, Cards.FromId(EnchantId), (IPlayable)s, c)) };
        }

        // 衍生附魔：英雄获得护甲时，当回合获得等量攻击力；双方的回合结束各清一次
        // （MultiTrigger 的写法同炉底燃料）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 6218b7594912）。
        [LeagueCard("TTN_811e", 100872, Version = "6218b7594912")]
        internal static void ConfigureEnchant(Card card)
        {
            card.Implemented = true;
            card.Power = new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.ARMOR) {
                        TriggerSource = TriggerSource.FRIENDLY,
                        FastExecution = true,
                        SingleTask = Gain
                    },
                    new Trigger(TriggerType.TURN_END) {
                        EitherTurn = true,
                        FastExecution = true,
                        SingleTask = Reset
                    })
            };
        }

        // NUM_1 记着本回合已经给出去的攻击力，NUM_2 记着是哪个回合给的。
        private static readonly ISimpleTask Gain = new CustomTask((g, c, s, t, stack) => {
            int gained = g.CurrentEventData?.EventNumber ?? 0;
            if (gained <= 0 || !(s is Enchantment marker)) return;
            marker[GameTag.TAG_SCRIPT_DATA_NUM_1] += gained;
            marker[GameTag.TAG_SCRIPT_DATA_NUM_2] = g.Turn;
            var hero = c.Hero;
            hero.AttackDamage = hero.AttackDamage - WeaponPart(c) + gained;
        });

        private static readonly ISimpleTask Reset = new CustomTask((g, c, s, t, stack) => {
            if (!(s is Enchantment marker)) return;
            int given = marker[GameTag.TAG_SCRIPT_DATA_NUM_1];
            if (given <= 0 || marker[GameTag.TAG_SCRIPT_DATA_NUM_2] != g.Turn) return;
            marker[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
            var hero = c.Hero;
            // 读数里含武器那份（回合结束触发发出时结束方还是 CurrentPlayer，Game.MainEnd 在
            // MainNext 换人之前），扣掉武器再扣这份攻击，只把基础攻击还原，武器不写进基础值。
            hero.AttackDamage = hero.AttackDamage - WeaponPart(c) - given;
        });

        // 武器的攻击是 Hero.AttackDamage 在基础攻击上另加的一份（只有自己的回合算），直接加会双算。
        private static int WeaponPart(Controller c) =>
            c.Game.CurrentPlayer == c ? c.Hero.Weapon?.AttackDamage ?? 0 : 0;
    }
}
