using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 刀锋女王凯瑞甘（SC_004，dbf 112846）：7 费 30 血 5 甲的传说英雄牌，多职业（死骑、恶魔猎手、猎人、术士，
    /// MULTIPLE_CLASSES 8453），异虫。卡表文本「战吼：召唤两个2/5的巢群虫后。对所有敌人造成3点伤害。」
    /// <para>规则出处（Hearthstone Wiki 的 Kerrigan, Queen of Blades 页，2026-12-13 下载原页读过）：卡面「Battlecry:
    /// Summon two 2/5 Hive Queens. Deal 3 damage to all enemies.」；全标签 HEALTH=30 COST=7 ARMOR=5 HERO_POWER=112847
    /// BATTLECRY=1 KEEP_HERO_CLASS=1 MULTIPLE_CLASSES=8453 ZERG=1；版本是补丁记录的最后一条「Patch 35.0.0.237510
    /// (2026-03-10): Now costs 7 (Down from 8)」（31.6.0，2025-02-18 把 Brood Queens 的文本改成 Hive Queens）。
    /// 页面备注「Much like Reno, Lone Ranger, playing a multi-class hero card does not change the player's class,
    /// instead keeping the class that the player was before playing the hero card.」——多职业的英雄牌不换职业，和孤胆
    /// 游侠雷诺（WW_0700）一样：新英雄沿用原英雄的生命上限和已受的伤害，护甲是原有的加牌面的 5 点（Actions/PlayCard
    /// 的 PlayHeroCore，引擎通用；带雷纳索尔王子的 40 血牌表里打出来还是 40 血基线，沿用 BaseHealth）。</para>
    /// <para>战吼的先后（先召唤巢群虫后、后伤害）来自负责人 2026-12-10 的一局：战吼先召唤两只巢群虫后，再把全部敌人（英雄和
    /// 随从）各打 3 点，敌方一只剩 1 血的爆炸绵羊被打死，它的亡语（对所有其他随从造成 2 点）把刚进场的两只巢群虫后打成了
    /// 2/3——正常的结算顺序。伤害不是法术伤害（卡面文本的 3 不带 $）。</para>
    /// </summary>
    internal static class KerriganQueenOfBlades
    {
        internal const string HiveQueen = "SC_003", Larva = "SC_003t", Shifting = "SC_003te", Ravage = "SC_004hp";

        [LeagueCard("SC_004", 112846, Version = "41a260d1a9ed")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 凯瑞甘自带残骸账（异虫英雄）：声明后残骸三道门按英雄走，不再依赖 GameConfig 的死骑开关
            // （实机记录 game-2026_12_10_09_03_57-07 第 91/101/116 步：海绵斧的残骸耐久照常养）。
            card.GrantsCorpses = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                // 先召唤两只巢群虫后（SummonTask 自己在满场时停下），再对全部敌人各造成 3 点。
                new SummonTask(HiveQueen, 2),
                new DamageTask(3, EntityType.ENEMIES)) };
        }

        /// <summary>
        /// 巢群虫后（SC_003，dbf 112834）：3 费 2/5 的可收集多职业普通随从，异虫。卡表文本「在你的回合结束时，获取一张可以变形成为随机异虫随从的幼虫。」
        /// （Hearthstone Wiki 的 Hive Queen 页，2026-12-13 下载原页读过；31.6.0，2025-02-18
        /// 由 Brood Queen 改名 Hive Queen）。回合结束只认拥有者的：TriggerType.TURN_END 不带 EitherTurn 时只在对局者的
        /// 回合结束发（Triggers/Trigger.cs 的 Validate）。负责人那一局里两只巢群虫后在拥有者回合结束各给了一只幼虫，对手的
        /// 回合结束不给。
        /// </summary>
        [LeagueCard("SC_003", 112834, Version = "d8965b98a637")]
        internal static void ConfigureHiveQueen(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = new AddCardTo(Larva, EntityType.HAND) } };
        }

        /// <summary>
        /// 幼虫（SC_003t，dbf 113569）：1 费 1/1 的不可收集多职业随从，异虫（卡页 Faction Zerg，全标签 ZERG=1）。
        /// 卡表文本「如果这张牌在你的手牌中，每个回合都会随机变成一张异虫随从牌。」
        /// <para>变身的时机（Hearthstone Wiki 的 Shifter Zerus 页，2026-12-13 下载原页读过；同措辞「Each turn this is in
        /// your hand」的卡）：「Even though the card text reads 'Each turn', Shifter Zerus transforms only at the start of
        /// the possessing player's turn. When drawn, it does not transform immediately but remains as Shifter Zerus until
        /// the start of the player's next turn.」——只在拥有者回合的开始变身，对手的回合不算。机制是引擎原来就有的
        /// （OG_123 的写法）：挂在手牌上的回合开始触发，变身后给 SC_003te，由附魔的同一触发接着变。负责人那一局：对手
        /// 眼里手牌里一直是幼虫，第 23 回合打出去时进战场的是一只异虫随从——变身对对手不可见，引擎里手里那张是什么、
        /// 打出去的就是什么。</para>
        /// <para>池子是「随机的异虫随从」，只数有行为的卡（Larva 页 Generated cards 一节：Zerg minions）；页面备注
        /// 「Larva cannot transform into Hive Queen.」把巢群虫后去掉。今天的池子只有跳虫一张，在 proof 里印出来。
        /// 变身不带身上已有的附魔（Hearthstone Wiki 的 Transform in hand 页：「Cards that transform in hand do not keep
        /// any enchantments when they transform.」），变身含法力值消耗。</para>
        /// </summary>
        [LeagueCard("SC_003t", 113569, Version = "496286c07f25")]
        internal static void ConfigureLarva(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                TriggerActivation = TriggerActivation.HAND,
                SingleTask = ComplexTask.Create(
                    ShiftIntoRandomZerg(EntityType.SOURCE),
                    new AddEnchantmentTask(Shifting, EntityType.SOURCE)) } };
        }

        /// <summary>
        /// 变形幼虫（SC_003te，dbf 113571）：卡表文本「随机变成一张异虫随从牌。」变过身的卡靠它接着
        /// 每个拥有者回合的开始再变（写法同 OG_123e）；打出时附魔随打出摘掉（RemoveWhenPlayed），变身的能力就没了
        /// （Shifter Zerus 页：「the transformation ability lost」）。
        /// </summary>
        [LeagueCard("SC_003te", 113571, Version = "166155afcc14")]
        internal static void ConfigureShifting(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power {
                Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1) { RemoveWhenPlayed = true },
                Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = ComplexTask.Create(
                        ShiftIntoRandomZerg(EntityType.TARGET),
                        new AddEnchantmentTask(Shifting, EntityType.TARGET)) } };
        }

        /// <summary>
        /// 毁灭跳击（SC_004hp，dbf 112847）：2 费英雄技能，多职业。卡表文本「造成$3点伤害，随机分配到所有敌人身上。
        /// （你每控制一个异虫随从都会提升！）」（「Deal $3 damage randomly split among all enemies. (Improved by Zerg
        /// minions you control!)」，Hearthstone Wiki 的 Ravage 页，2026-12-13 下载原页读过，页面没有备注）。
        /// <para>「Improved by」是「每只你控制的异虫随从 +1」：总伤害 = 3 + 异虫随从数，随机分到所有敌人。依据是负责人
        /// 2026-12-10 那一局：毁灭跳击用了四次，总伤害 5、3、3、4，当时场上的异虫随从是两只巢群虫后、零、零、一只爬行者——非
        /// 异虫的随从不加。文本的 $3 是英雄技能伤害：加上英雄的英雄技能伤害（野火 BAR_546 那一类），有「英雄技能伤害翻倍」
        /// 时翻倍，同 Actions/Generic 的 DamageCharFunc 里英雄技能那一支；不吃法术伤害。先算总量，再拆成一点的随机命中
        /// （同奥术导弹 EX1_277 的做法；死亡结算留在技能序列之外）。</para>
        /// </summary>
        [LeagueCard("SC_004hp", 112847, Version = "11391c0275e4")]
        internal static void ConfigureRavage(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                int zerg = c.BoardZone.CountInteractable(m => FamilyRules.Is(m, CardFamily.Zerg));
                int total = DamageArithmetic.Add(3 + zerg, c.Hero.HeroPowerDamage);
                if (c.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE] > 0)
                    total = DamageArithmetic.Double(total, c.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE]);
                SplitHits.Inline(g, c, s, total, OneHit(), deathProcessing: false);
            }) };
        }

        // 毁灭跳击的一跳：随机一个没有濒死的敌人受 1 点。选目标和 ComplexTask.DamageRandomTargets 一样；造伤不用 DamageTask，
        // 它经 DamageCharFunc，英雄技能那一支会给每一跳再加一次英雄技能伤害，而 $3 的加成已经算进总量了。
        private static ISimpleTask OneHit() => ComplexTask.Create(
            new SplitTask(1, EntityType.ENEMIES), new FilterStackTask(SelfCondition.IsNotDead),
            RandomTask.Harmful(1, EntityType.STACK),
            new CustomTask((g, c, s, t, stack) => {
                if (!(stack?.Playables?[0] is ICharacter victim) || victim.IsDead) return;
                bool lifesteal = HealingRules.BeginDamage(s as IPlayable);
                try { victim.TakeDamage(s as IPlayable, 1); }
                finally { if (lifesteal) HealingRules.EndDamage(s as IPlayable); }
            }));

        // 幼虫变身的那一下：type 说变身的是哪个实体（幼虫自己的触发里是 SOURCE，附魔的触发里是 TARGET）。
        // 池子照 ChangeEntityTask.GetCardList 的口径：本局随机池（PoolDestination.Hand）里的随从、异虫、不是巢群虫后；现在
        // 变成的那张可以再变回来（Hearthstone Wiki 的 Transform in hand 页：「Transform in hand minions can transform
        // into themselves」），原版幼虫不可收集、本来就不在池子里。池子里没有牌时不变身。变身是引擎自己的
        // ChangeEntityBlock，摘掉身上已有的附魔。
        private static ISimpleTask ShiftIntoRandomZerg(EntityType type) => new CustomTask((g, c, s, t, k) => {
            IPlayable self = type == EntityType.SOURCE ? s as IPlayable : t;
            if (self?.Zone is not HandZone) return;
            Card[] pool = Cards.RandomPool(g, PoolDestination.Hand, self).All
                .Where(p => p.Type == CardType.MINION && FamilyRules.Is(p, CardFamily.Zerg)
                    && p.Id != HiveQueen).ToArray();
            if (pool.Length == 0) return;
            Generic.ChangeEntityBlock.Invoke(self.Controller, self, pool.Choose(g.Random), true);
        });
    }
}
