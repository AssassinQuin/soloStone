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
    internal static partial class KerriganQueenOfBlades
    {
        internal const string HiveQueen = "SC_003", Larva = "SC_003t", Shifting = "SC_003te", Ravage = "SC_004hp";

        [LeagueCard("SC_004", 112846, Version = "41a260d1a9ed")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 凯瑞甘自带残骸账（异虫英雄）：声明后残骸三道门按英雄走，不再依赖 GameConfig 的死骑开关
            // （实机记录 game-2026_12_10_09_03_57-07 第 91/101/116 步：海绵斧的残骸耐久照常养）。
            card.GrantsCorpses = true;
            FamilyRules.Declare(card, CardFamily.Zerg);
            card.Power = new Power { PowerTask = ComplexTask.Create(
                // 先召唤两只巢群虫后（SummonTask 自己在满场时停下），再对全部敌人各造成 3 点。
                new SummonTask(HiveQueen, 2),
                new DamageTask(3, EntityType.ENEMIES)) };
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
