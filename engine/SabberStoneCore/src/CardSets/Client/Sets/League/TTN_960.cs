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
    internal static partial class SargerasTheDestroyer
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
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { ToTheVoid, Inferno, LegionInvasion };
            // 战吼：打开一扇传送门（召唤满时 SummonTask 自己停）。
            card.Power = new Power { PowerTask = new SummonTask(Portal) };
        }

        // 从扭曲虚空（portal）召唤 amount 个 cardId： SummonTask 自己在满场时停；带 FelFueled 的传送门，
        // 召唤出来的带邪能灌注（TTN_960t4e，+2 生命和嘲讽）。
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
