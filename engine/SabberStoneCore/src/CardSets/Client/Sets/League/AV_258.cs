using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 元素使者布鲁坎（AV_258，dbf 67779）：8 费 30 血 5 甲的萨满传说英雄牌。卡表文本「战吼：唤起两种元素之力！」
    /// （「Battlecry: Call upon the power of two Elements!」），卡表 HERO_POWER 标签指 AV_258pt7。
    /// 规则出处（Hearthstone Wiki 的 Bru'kan of the Elements 页，2026-12-13 下载原页读过；页面唯一的外部出处是
    /// 2021-11-19 的卡牌揭幕推文 @ben_heathstone/1461862094601703429，原文只是揭幕公告，没有规则）：
    /// 「Battlecry allows you to choose 2 of 4 Hero Powers to resolve their effects immediately: Earth Invocation, Water
    /// Invocation, Fire Invocation, or Lightning Invocation, then replace your current Hero Power with one of the other 2.」
    /// 「You cannot choose the same choice twice in a Battlecry.」——第二步的选择里没有第一步选中的那张；
    /// 「Bru'kan of the Elements' Battlecry result will proceed only after the player completes choosing.」——两步都答完
    /// 战吼才算打完，这是引擎的战吼选择本来就会的（Actions/DecisionBattlecry.cs 的等待和续跑）。
    /// 两步选择照乐队经理的写法（Sets/League/ETC_080.cs）：DecisionBattlecryTask 加 DiscoverThenContinueTask，第一步
    /// 四个祈咒里选一个，第二步在剩下三个里选一个，每次选中把那张英雄技能的效果当场跑一遍，然后技能换成没选的两个之一。
    /// 生效是跑英雄技能的任务，不走施放法术（页面写的是「2 of 4 Hero Powers to resolve their effects immediately」；
    /// 英雄技能的效果不是法术，不该触发「你施放法术之后」）。四张 0 费法术衍生牌（AV_258t 到 t4）文本相同，各写各的
    /// 行为，战吼不施放它们。
    /// 「换上没选的两个之一」是玩家选还是随机，页面没有写，揭幕推文里也没有：照同一页点的 Dr. Boom, Mad Genius 的同类
    /// 句子「otherwise chosen at random」（Actions/SwappingHeroPowerRules.cs 引的出处）随机。这是读法，记在追踪表第 9 节。
    /// 「Swaps each turn」的时机：布鲁坎页写的是回合开始（「always swapped randomly at the start of your turn, similarly
    /// to Dr. Boom, Mad Genius'」），Dr. Boom 页写的是回合结束；照引擎现成的共用规则 SwappingHeroPowerRules.EachTurn
    /// （拥有者回合结束换、不连续两次同一个），不为这一张卡另写时机。这也是读法，第 9 节。四个祈咒技能和两个总技能
    /// 都带这个触发器，池都是这四个；被换下去的技能的触发器由 SwappingHeroPowerRules.Replace 自己摘掉。
    /// 英雄牌换英雄、加护甲、装卡表指向的技能是引擎原来就会的（Actions/PlayCard.cs 的 PlayHeroCore）。
    /// </summary>
    internal static class BrukanOfTheElements
    {
        internal const string Earth = "AV_258pt", Water = "AV_258p2", Fire = "AV_258pt3", Lightning = "AV_258pt4";

        /// <summary>四个祈咒：战吼两步选择的对象、「换上没选的两个之一」的来源、「每回合切换」的池，都是它们。</summary>
        internal static readonly string[] Invocations = { Earth, Water, Fire, Lightning };

        // 总技能：AV_258pt7 是卡表指向的技能（雷诺的手枪的位置），AV_258p 是 wiki 标成 unused 的旧技能，文本相同。
        internal const string Command = "AV_258pt7", Mastery = "AV_258p";

        // 和四个祈咒同文本的四张 0 费法术，和土灵守护者。
        internal const string EarthSpell = "AV_258t", WaterSpell = "AV_258t2", FireSpell = "AV_258t3", LightningSpell = "AV_258t4";
        internal const string Elemental = "AV_258t6";

        // 本局战吼里已选过的祈咒，一位一个，记在打出的英雄实体上（棋子级状态用实体标签，同 OldGodRules.Used；
        // 卡文件自己的内部标签同 TTN_960 的 FelFueledTag）。为什么不用续跑栈：DiscoverThenContinueTask 打开选择时
        // 把栈上已有的选择清掉（Effects/DiscoverThenContinueTask.cs 的 Open），第二步就看不到第一步选过的那张；
        // 乐队经理的同一道题是把状态放在乐队里，这里的选择状态放在英雄实体上，战吼收尾时清掉。
        private const GameTag PickedInvocations = (GameTag)32705;

        [LeagueCard("AV_258", 67779, Version = "986d39e41e7f")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DecisionBattlecryTask("league/av-258/v1",
                // 第一步：四个祈咒里选一个，选中的当场生效。
                new DiscoverThenContinueTask((g, c, s, k) => Invocations.Select(Cards.FromId).ToArray()),
                new CustomTask((g, c, s, t, k) => Invoke(g, s, k)),
                // 第二步：剩下的三个里再选一个（选过的不上，wiki 的「You cannot choose the same choice twice」）。
                new DiscoverThenContinueTask((g, c, s, k) => Unpicked(s).Select(Cards.FromId).ToArray()),
                new CustomTask((g, c, s, t, k) => Invoke(g, s, k)),
                // 技能换成没选的两个之一（随机；「one of the other 2」没写怎么选，读法见文件注释），然后清掉本局战吼的记录。
                new CustomTask((g, c, s, t, k) =>
                {
                    SwappingHeroPowerRules.Replace(c, s, Unpicked(s));
                    s[PickedInvocations] = 0;
                })) };
        }

        // 选中的祈咒当场生效：把那张英雄技能自己的效果跑一遍再结算。不是施放法术：四张同文本的法术衍生牌不从这里走。
        private static void Invoke(Game game, IEntity source, TaskStack stack)
        {
            var chosen = stack.Playables.Last();
            chosen.ActivateTask(PowerActivation.POWER);
            game.ProcessTasks();
            source[PickedInvocations] |= 1 << Array.IndexOf(Invocations, chosen.Card.Id);
        }

        // 还没选过的祈咒（ID）。
        private static string[] Unpicked(IEntity source) => Invocations
            .Where((id, i) => (source[PickedInvocations] & (1 << i)) == 0).ToArray();

        // 总技能没有自己可点的效果（卡面文本「Call upon a different Element every turn!」说的就是切换）。
        // AV_258pt7 是卡表指向的技能：英雄牌打出时它先就位，战吼的收尾马上把它换成祈咒；万一带不出收尾
        // （英雄技能被禁的场合），它留在技能位上过了回合也会换，兜底的写法同雷诺的手枪。
        // AV_258p 是 wiki 标成 unused 的旧技能（「a temp Hero Power for visual representation only. It will be
        // immediately replaced once Bru'kan's Battlecry is resolved.」）：引擎从卡表标签装的是 AV_258pt7，这张进不了
        // 技能位；文本相同，兜底的触发相同。
        [LeagueCard("AV_258pt7", 82021, Version = "d3c3fc967ee6")]
        internal static void ConfigureCommand(Card card) => Placeholder(card);

        [LeagueCard("AV_258p", 67802, Version = "d3c3fc967ee6")]
        internal static void ConfigureMastery(Card card) => Placeholder(card);

        private static void Placeholder(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = SwappingHeroPowerRules.EachTurn(Invocations) };
        }

        // 大地祈咒（AV_258pt，dbf 70519）：「召唤两个2/3并具有嘲讽的元素。每回合切换。」
        [LeagueCard("AV_258pt", 70519, Version = "883c5706ddc8")]
        internal static void ConfigureEarth(Card card) => Invocation(card, new SummonTask(Elemental, 2));

        // 流水祈咒（AV_258p2，dbf 70520）：「为所有友方角色恢复#6点生命值。每回合切换。」友方角色是英雄加随从
        // （IncludeTask 的 FRIENDS）。
        [LeagueCard("AV_258p2", 70520, Version = "e614836ee575")]
        internal static void ConfigureWater(Card card) => Invocation(card, new HealTask(6, EntityType.FRIENDS));

        // 火焰祈咒（AV_258pt3，dbf 70521）：「对敌方英雄造成$6点伤害。每回合切换。」
        [LeagueCard("AV_258pt3", 70521, Version = "9dcad80e1858")]
        internal static void ConfigureFire(Card card) => Invocation(card, new DamageTask(6, EntityType.OP_HERO));

        // 闪电祈咒（AV_258pt4，dbf 70522）：「对所有敌方随从造成$2点伤害。每回合切换。」
        [LeagueCard("AV_258pt4", 70522, Version = "9cecc2107cc1")]
        internal static void ConfigureLightning(Card card) => Invocation(card, new DamageTask(2, EntityType.OP_MINIONS));

        // 四个祈咒的共同点：2 费英雄技能，自带效果，回合结束时换池里的另一个。
        private static void Invocation(Card card, ISimpleTask effect)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = effect, Trigger = SwappingHeroPowerRules.EachTurn(Invocations) };
        }

        // 大地祈咒的法术衍生牌（AV_258t，dbf 67815）：0 费法术，「召唤两个2/3并具有嘲讽的元素。」
        [LeagueCard("AV_258t", 67815, Version = "fb8dab38f1b1")]
        internal static void ConfigureEarthSpell(Card card) => Spell(card, new SummonTask(Elemental, 2));

        // 流水祈咒的法术衍生牌（AV_258t2，dbf 67816）：0 费法术，「为所有友方角色恢复6点生命值。」
        [LeagueCard("AV_258t2", 67816, Version = "c4b58d42aa73")]
        internal static void ConfigureWaterSpell(Card card) => Spell(card, new HealTask(6, EntityType.FRIENDS));

        // 火焰祈咒的法术衍生牌（AV_258t3，dbf 67817）：0 费法术，「对敌方英雄造成6点伤害。」
        [LeagueCard("AV_258t3", 67817, Version = "e133cb5e78c5")]
        internal static void ConfigureFireSpell(Card card) => Spell(card, new DamageTask(6, EntityType.OP_HERO));

        // 闪电祈咒的法术衍生牌（AV_258t4，dbf 67818）：0 费法术，「对所有敌方随从造成2点伤害。」
        [LeagueCard("AV_258t4", 67818, Version = "2ea44ab8360a")]
        internal static void ConfigureLightningSpell(Card card) => Spell(card, new DamageTask(2, EntityType.OP_MINIONS));

        // 四张法术衍生牌的共同点：0 费法术，效果和同名的祈咒一样；它们是衍生牌，战吼不施放它们（见文件注释）。
        private static void Spell(Card card, ISimpleTask effect)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = effect };
        }

        // 土灵守护者（AV_258t6，dbf 70123）：2 费 2/3 的元素随从，嘲讽是卡表自带的标签，自己没有行为。
        [LeagueCard("AV_258t6", 70123, Version = "3a219d269c9d")]
        internal static void ConfigureElemental(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }
    }
}
