using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 孤胆游侠雷诺（WW_0700，dbf 103471）：8 费 30 血 5 甲的中立传说英雄牌。卡表文本「战吼：如果你的套牌里没有相同的牌，
    /// 将所有敌方随从移出对战。」
    /// 规则出处（Hearthstone Wiki 的 Reno, Lone Ranger 页，2026-12-13 下载原页读过）：卡面「Battlecry: If your deck started with no
    /// duplicates, remove all enemy minions from the game.」（补丁 31.0.3，2024-11-21 起的现行文本；补丁 32.0.0，2025-03-18 起是 8 费）；
    /// 全标签 CLASS=12 COST=8 HEALTH=30 ARMOR=5 HERO_POWER=103472 BATTLECRY=1 KEEP_HERO_CLASS=1；备注「Reno does not swap the player's
    /// class into a neutral one, and instead keeps the class that the player was before playing the hero card.」。
    /// 换英雄本身是引擎通用的（PlayCard.PlayHeroCore）：新英雄沿用原英雄的生命上限和已受的伤害，护甲是原有的加牌面的 5 点，
    /// 职业是中立的英雄牌不换职业，和那条备注一致。「开局时没有重复的牌」是 DeckbuildingRules.StartedWithNoDuplicates；
    /// 移出对局走引擎自己的 Generic.RemoveMinionFromGame——Hearthstone Wiki 的 Remove from game 页（同日读）：「cards that are
    /// removed from the game don't activate any on-discard effects and don't count as having died that game.」。
    /// 英雄技能雷诺的手枪（WW_0700p，卡表文本「发射当回合的魔法枪弹！」）和七种子弹（都是 2 费，「造成$2点伤害」加一句效果，
    /// 再一句「每回合切换」）写在同一个文件里；子弹每回合切换的规则和出处在 Actions/SwappingHeroPowerRules。打出雷诺时先就位的
    /// 是手枪，英雄牌的任务随即把本回合的子弹换上（先上膛，后战吼）。依据是同一页的一条修正记录（补丁 28.2.1，2023-12-08）：
    /// 「Fixed a bug where, if Reno, Lone Ranger was played while Hero Powers were disabled (like with a Mindbreaker in play),
    /// his Hero Power would not update.」——英雄牌打出时技能就要更新一次。第一次换是哪一刻，页面上没有明写，这是我的读法，
    /// 第 9 节记了。
    /// 自然枪弹的「发现一张法术牌」用引擎的类型化发现（DiscoverType.SPELL，职业加中立的法术池，选中的进手牌，同解读手相 DMF_187）。
    /// </summary>
    internal static class RenoLoneRanger
    {
        internal const string Handcannon = "WW_0700p";
        internal const string Arcane = "WW_0700p1", Frost = "WW_0700p2", Fire = "WW_0700p3", Holy = "WW_0700p4",
            Nature = "WW_0700p5", Shadow = "WW_0700p6", Fel = "WW_0700p7";
        internal const string HolyBuff = "WW_0700p4e1";
        /// <summary>本局的七种子弹：切换时从中随机换一颗。</summary>
        internal static readonly string[] Bullets = { Arcane, Frost, Fire, Holy, Nature, Shadow, Fel };

        [LeagueCard("WW_0700", 103471, Version = "b00b50c6fc2e")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                // 先上膛：本回合的子弹换到技能位上。
                SwappingHeroPowerRules.Replace(c, s, Bullets);
                // 战吼：开局时没有重复的牌才生效。不是消灭：敌方随从一个个移出对局（先抄一份名单，边移边改场）。
                if (!DeckbuildingRules.StartedWithNoDuplicates(c)) return;
                foreach (var minion in c.Opponent.BoardZone.ToArray())
                    Generic.RemoveMinionFromGame(minion);
            }) };
        }

        // 雷诺的手枪（WW_0700p，dbf 103472）：「发射当回合的魔法枪弹！」2 费英雄技能，自己没有效果可点，英雄牌打出时它先就位。
        // 它也带着切换的触发：手枪留在技能位上过了回合（英雄牌的任务没有跑到），回合结束时同样换上一颗子弹。
        [LeagueCard("WW_0700p", 103472, Version = "3f4fc2920360")]
        internal static void ConfigureHandcannon(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = SwappingHeroPowerRules.EachTurn(Bullets) };
        }

        // 奥术枪弹（WW_0700p1，dbf 103473）：「造成$2点伤害。复原2个法力水晶。每回合切换。」复原走引擎自己的
        // EffectContext.RefreshMana（同雷霆绽放 SCH_427）：技能花掉的 2 个正好回来。
        [LeagueCard("WW_0700p1", 103473, Version = "925a90244eab")]
        internal static void ConfigureArcaneBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET),
            new CustomTask((g, c, s, t, k) => new EffectContext(g, c.Id, s.Id, t?.Id, k).RefreshMana(2))));

        // 冰霜枪弹（WW_0700p2，dbf 103474）：「造成$2点伤害。获得$d4点护甲值。每回合切换。」
        [LeagueCard("WW_0700p2", 103474, Version = "815621941476")]
        internal static void ConfigureFrostBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new ArmorTask(4)));

        // 火焰枪弹（WW_0700p3，dbf 103475）：「造成$2点伤害，再对所有敌方随从造成$1点伤害。每回合切换。」
        [LeagueCard("WW_0700p3", 103475, Version = "94fb61b8ce33")]
        internal static void ConfigureFireBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new DamageTask(1, EntityType.OP_MINIONS)));

        // 神圣枪弹（WW_0700p4，dbf 103476）：「造成$2点伤害。随机使一个友方随从获得+2/+2。每回合切换。」
        // 随机一个友方随从照引擎的写法（RandomTask 放进栈，附魔发给栈里的；场上没有友方随从时栈是空的，什么都不发生）。
        [LeagueCard("WW_0700p4", 103476, Version = "71cd6754a281")]
        internal static void ConfigureHolyBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET),
            new RandomTask(1, EntityType.MINIONS),
            new AddEnchantmentTask(HolyBuff, EntityType.STACK)));

        // 圣弹快乐（WW_0700p4e1，dbf 103481）：神圣枪弹的附魔，卡表文本「+2/+2。」
        [LeagueCard("WW_0700p4e1", 103481, Version = "1be41a1d34a4")]
        internal static void ConfigureHolyBuff(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(2)) };
        }

        // 自然枪弹（WW_0700p5，dbf 103478）：「造成$2点伤害。发现一张法术牌。每回合切换。」
        [LeagueCard("WW_0700p5", 103478, Version = "ce9c46c68297")]
        internal static void ConfigureNatureBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new DiscoverTask(DiscoverType.SPELL)));

        // 暗影枪弹（WW_0700p6，dbf 103479）：「造成$2点伤害。随机召唤一个法力值消耗为（3）的随从。每回合切换。」
        // 随机 3 费照引擎自己的随机随从任务加召唤（同阿曼苏尔的英雄视界 TTN_429t3；满场时 SummonTask 自己停）。
        [LeagueCard("WW_0700p6", 103479, Version = "02581d60dcf3")]
        internal static void ConfigureShadowBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET),
            new RandomMinionTask(GameTag.COST, 3),
            new SummonTask()));

        // 邪能枪弹（WW_0700p7，dbf 104455）：「造成$2点伤害。抽一张牌。每回合切换。」
        [LeagueCard("WW_0700p7", 104455, Version = "2fe08e318cc1")]
        internal static void ConfigureFelBullet(Card card) => Bullet(card, ComplexTask.Create(
            new DamageTask(2, EntityType.TARGET), new DrawTask(1)));

        // 七种子弹的共同点：都要有目标（「造成$2点伤害」），回合结束时换下一颗。
        private static void Bullet(Card card, ISimpleTask effect)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power { PowerTask = effect, Trigger = SwappingHeroPowerRules.EachTurn(Bullets) };
        }
    }
}
