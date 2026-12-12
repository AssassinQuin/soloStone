using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 灭世泰坦萨格拉斯（TTN_960，dbf 97702）：9 费 6/12 术士传说恶魔。「泰坦。战吼：打开一扇传送门，每回合召唤两个 3/2 的小鬼。」
    /// 泰坦本身（三个技能怎么用）在 Actions/TitanRules；这里只写他自己的话：战吼开传送门，和三个技能牌各自做什么。
    /// 规则（Hearthstone Wiki 的 Sargeras, the Destroyer 页，2026-12-12 查）：传送门是永久随从，「cannot be affected or
    /// targeted by any means, except Sargeras' abilities」（卡表里它是 UNTOUCHABLE，引擎的 Interactable 自然看不见它）；
    /// 三个技能都要有友方的扭曲虚空才有效果——被直接召唤进场的萨格拉斯技能照常能用，只是没有传送门时什么都不做；
    /// 有友方传送门就够，不管是谁开 的，传送门再多每个技能也只结算一次；「To the Void! does not destroy minions, but rather
    /// removes all other minions from the game」（不走死亡、不触发亡语）；「Inferno! only triggers once. It does not replace
    /// any future Imps」；「Legion Invasion! only affects demons summoned from the Twisting Nether on later turns. It will not
    /// buff any that are currently in play」。
    /// 三个技能在卡面上的顺序：维基的表按字母排，看不出顺序；这里照卡表的衍生编号（t2 送入虚空、t3 地狱火、t4 军团入侵），
    /// 暴雪给泰坦技能牌编号是照卡面顺序发的——这是我的读法，报告里记了。
    /// 地狱火 TTN_960t5（6 费 6/6 恶魔）引擎自带的定义文件里已有、无行为可写，不在这里登记。
    /// </summary>
    internal static class SargerasTheDestroyer
    {
        internal const string Portal = "TTN_960t";
        internal const string ToTheVoid = "TTN_960t2";
        internal const string Inferno = "TTN_960t3";
        internal const string LegionInvasion = "TTN_960t4";
        internal const string FelFueled = "TTN_960t4e";
        internal const string FelFueledPortal = "TTN_960t4e2";
        internal const string Infernal = "TTN_960t5";
        internal const string Imp = "TTN_960t6";

        // 军团入侵后传送门身上的记号（引擎内部标签，32700 起是古神自留的，这里用 32704）。
        // 不查 AppliedEnchantments：模拟器不开 History，纯数值附魔不建实体（Generic.AddEnchantmentBlock 只在需要时建）。
        internal const GameTag FelFueledTag = (GameTag)32704;

        [LeagueCard("TTN_960", 97702, Version = "406cf8e6ac29")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { ToTheVoid, Inferno, LegionInvasion };
            // 战吼：打开一扇传送门（召唤满时 SummonTask 自己停）。
            card.Power = new Power { PowerTask = new SummonTask(Portal) };
        }

        // 扭曲虚空（TTN_960t，dbf 97703）：11 费 0/1，UNTOUCHABLE（卡表标签）。「在你的回合结束时，召唤两个 3/2 的小鬼。」
        // 回合结束触发不带 EitherTurn，只在它主人的回合结束时点亮（同失控模块）。军团入侵之后，它召唤的小鬼带 +2 生命和嘲讽。
        [LeagueCard("TTN_960t", 97703, Version = "14cadb6b4005")]
        internal static void ConfigurePortal(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                SingleTask = new CustomTask((g, c, s, t, k) => SummonFromTheNether(g, c, (Minion)s, Imp, 2))
            } };
        }

        // 送入虚空！（TTN_960t2，dbf 97706）：「将所有其他随从送入扭曲虚空。」不是消灭：移出对局，不走死亡、不触发亡语
        // （Wiki 注明）。三个技能都要有友方传送门才有效果（Wiki：All of Sargeras' abilities depend on The Twisting Nether）。
        // 传送门是 UNTOUCHABLE，Interactable 看不见它，自然留下；发技能的泰坦自己除外。
        [LeagueCard("TTN_960t2", 97706, Version = "a15996d3621a")]
        internal static void ConfigureToTheVoid(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                if (FriendlyPortal(c) == null) return;
                var titan = (Minion)s;
                foreach (var board in new[] { c.BoardZone, c.Opponent.BoardZone })
                    foreach (var minion in board.Interactable)
                    {
                        if (minion.Id == titan.Id) continue;
                        minion.Zone.Remove(minion);
                        minion.Reset();
                        if (g.History)
                        {
                            minion[GameTag.ZONE_POSITION] = 0;
                            g.PowerHistory.Add(PowerHistoryBuilder.HideEntity(minion.Id, Zone.REMOVEDFROMGAME));
                        }
                        minion.Controller.SetasideZone.AddWithoutZoneTag(minion);
                        minion[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
                    }
            }) };
        }

        // 地狱火！（TTN_960t3，dbf 97708）：「从扭曲虚空召唤两个 6/6 的地狱火。」没有友方传送门就什么都不做
        // （技能照常算用过，Wiki：被召唤的萨格拉斯技能能用、没传送门就没效果）。地狱火也是「从扭曲虚空召唤的恶魔」，
        // 军团入侵在先就带 +2 生命和嘲讽——这是我的读法（Wiki 只说「demons summoned from the Twisting Nether」，地狱火的
        // 卡面自己也叫「from the Twisting Nether」），报告里记了。
        [LeagueCard("TTN_960t3", 97708, Version = "e15a07bc4965")]
        internal static void ConfigureInferno(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var portal = FriendlyPortal(c);
                if (portal == null) return;
                SummonFromTheNether(g, c, portal, Infernal, 2);
            }) };
        }

        // 军团入侵！（TTN_960t4，dbf 97709）：「之后从扭曲虚空召唤的恶魔具有 +2 生命和嘲讽。」给友方传送门挂 Fel Fueled
        // （TTN_960t4e2），之后从它出来的小鬼、地狱火带 TTN_960t4e。已经在场的不加（Wiki：only affects demons summoned
        /// from the Twisting Nether on later turns）。多个传送门时取最左边一个（Wiki 的优先级规则——各找各开的门、
        // 没有门共享——一扇门时等价；近似的注释在报告里）。
        [LeagueCard("TTN_960t4", 97709, Version = "55a9f7d2436b")]
        internal static void ConfigureLegionInvasion(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                var portal = FriendlyPortal(c);
                if (portal == null) return;
                // 近似：多个传送门时影响哪一个，照位置取第一个；Wiki 的规则按「谁开的门归谁」，一扇门（常态）时等价。
                Generic.AddEnchantmentBlock(g, Cards.FromId(FelFueledPortal), (IPlayable)s, portal);
                portal[FelFueledTag] = 1;
            }) };
        }

        // 邪能灌注（TTN_960t4e，dbf 100112）：「+2 生命和嘲讽。」挂在从小鬼、地狱火身上。生命用带类型的
        // Health.Effect（普通 Effect 写标签，随从的血不读它）；嘲讽照引擎里附魔给嘲讽的惯例用 SET（ADD 写不进 HasTaunt）。
        [LeagueCard("TTN_960t4e", 100112, Version = "48f9e7044bf0")]
        internal static void ConfigureFelFueled(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant(Effects.Health_N(2), new Effect(GameTag.TAUNT, EffectOperator.SET, 1)) };
        }

        // 邪能灌注（TTN_960t4e2，dbf 105567）：「从本随从召唤的恶魔具有 +2 生命和嘲讽。」挂在传送门身上，
        // 效果本身走 FelFueledTag 这个记号；这里的空附魔只是让 AddEnchantmentBlock 有个合法的 Power。
        [LeagueCard("TTN_960t4e2", 105567, Version = "e25b192596f8")]
        internal static void ConfigureFelFueledPortal(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { Enchant = new Enchant() };
        }

        // 小鬼（TTN_960t6，dbf 101511）：2 费 3/2 恶魔，白板，数值来自定义行。
        [LeagueCard("TTN_960t6", 101511, Version = "dd16836e3850")]
        internal static void ConfigureImp(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        }

        // 从扭曲虚空（portal）召唤 amount 个 cardId： SummonTask 自己在满场时停；带 FelFueled 的传送门，
        // 召唤出来的带 +2 生命和嘲讽（TTN_960t4e）。
        private static void SummonFromTheNether(Game g, Controller c, Minion portal, string cardId, int amount)
        {
            var stack = new TaskStack { Playables = new System.Collections.Generic.List<IPlayable>() };
            new SummonTask(SummonSide.DEFAULT, Cards.FromId(cardId), addToStack: true, amount: amount)
                .Process(g, c, portal, null, stack);
            if (portal[FelFueledTag] == 0) return;
            foreach (var summoned in stack.Playables)
                if (summoned.Zone == c.BoardZone)
                    Generic.AddEnchantmentBlock(g, Cards.FromId(FelFueled), portal, summoned);
        }

        // c 的扭曲虚空传送门（UNTOUCHABLE，Interactable 看不见，得走整个战场）；没有就是 null。
        private static Minion FriendlyPortal(Controller c) =>
            c.BoardZone.FirstOrDefault(m => m.Card.Id == Portal);
    }
}
