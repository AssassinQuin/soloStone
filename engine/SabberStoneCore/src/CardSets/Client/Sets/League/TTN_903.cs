using SabberStoneCore.Actions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 生命的缚誓者艾欧娜尔（TTN_903，dbf 96671）：10 费 5/7 德鲁伊传说泰坦。「泰坦。随从用了泰坦技能之后，召唤一条
    /// 5/5 的、具有嘲讽的古树。」泰坦本身（三个技能怎么用）在 Actions/TitanRules；「随从用了泰坦技能之后」的钩子也在
    /// 那里（TitanRules.AfterAbility，TriggerType.AFTER_TITAN_ABILITY，TriggerSource.SELF 只认自己用的技能），
    /// 这里只写她的三个技能牌各做什么和召唤的古树。
    /// 规则出处（Hearthstone Wiki 的 Eonar, the Life-Binder 页）：卡面「After this uses an ability,
    /// summon a 5/5 Ancient with Taunt」；全标签 CLASS=2 COST=10 ATK=5 HEALTH=7 TITAN=1（艾欧娜尔自己没有嘲讽，嘲讽是召唤出来的古树的）。召唤满场时
    /// SummonTask 自己停（同萨格拉斯传送门的写法）。三个技能在卡面上的顺序照卡表衍生编号（t 自行生长、t2 丰饶收获、
    /// t3 繁茂似锦）——和萨格拉斯同一读法，第 9 节记了。
    /// 各技能照卡面文字找的同款：抽到手牌满（Bag of Stuffing，DungeonRunActiveTreasures：抽到满、牌库空就停）；
    /// 英雄回满血（HealFullTask(EntityType.HERO)，上游的多个回满写法）；法力结晶回满（EffectContext.RefreshMana 照
    /// BE 的 ArrivalRules 的惯例：只降 RESOURCES_USED，不解锁过载、不加结晶上限）。
    /// </summary>
    internal static class EonarTheLifeBinder
    {
        internal const string Growth = "TTN_903t";
        internal const string Harvest = "TTN_903t2";
        internal const string Flourish = "TTN_903t3";
        internal const string Ancient = "TTN_903t4";

        [LeagueCard("TTN_903", 96671, Version = "40ba03f8cb01")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            // 三个技能，照卡面顺序；技能怎么用、怎么代替攻击是 Actions/TitanRules 的事。
            card.TitanAbilities = new[] { Growth, Harvest, Flourish };
            // 「随从用了泰坦技能之后，召唤一条 5/5 的、具有嘲讽的古树」：挂在技能之后的触发上。
            // 古树的落位是泰坦右侧一格（SummonSide.RIGHT 以触发来源的自己为锚）：重演记录里场上泰坦后面还有
            // 别的随从时，古树插在泰坦身后、把后面的往右挤，不去场右端——game-2026_12_11_08_46_21-07 第 38 步
            // （3/4 泰坦在 2 号位、左边洛欧塞布，古树落 3 号位）、第 50 步（泰坦在 4 号位、右边还有随从，古树落 5 号位）、
            // 第 53 步（泰坦在 2 号位、右边四个，古树落 3 号位）；game-2026_12_08_18_56_32-13 第 53 步（泰坦在 2 号位、
            // 右边四个，古树落 3 号位）。六次全部是「泰坦位 +1」。wiki 的 Eonar 页 article_notes 没写落位，照记录。
            card.Power = new Power { Trigger = TitanRules.AfterAbility(new SummonTask(Ancient, SummonSide.RIGHT)) };
        }

        // 自行生长（TTN_903t，dbf 96707）：「抽牌，直到你的手牌已满。」引擎自己的抽牌路径一张一张抽，
        // 手牌满或牌库空就停（Bag of Stuffing 的写法）；抽满被烧掉的照抽牌路径自己的规矩。
        // 抽牌保险丝（净进展判）：一次抽既没让手牌变多、也没让牌库变少，就是「抽到即施放、施放又洗回牌库」
        // 的回灌形态（翡翠 idols 族）——两个停止条件永远不成立，无界循环把一次模拟挂满一局（2026-12-24
        // round-6 第 10 局实证：CPU 满转、43 分钟 9.3GB）。有进展（手牌向满走、或牌库向空走）就照常继续，
        // 真实对局里带着合法回灌抽牌的走向不变（回放记录对账）。
        [LeagueCard("TTN_903t", 96707, Version = "140a1927727c")]
        internal static void ConfigureGrowth(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                int lastHand = -1, lastDeck = -1;
                while (!c.HandZone.IsFull && !c.DeckZone.IsEmpty)
                {
                    if (c.HandZone.Count <= lastHand && c.DeckZone.Count >= lastDeck) break;
                    lastHand = c.HandZone.Count;
                    lastDeck = c.DeckZone.Count;
                    Generic.Draw(c);
                }
            }) };
        }

        // 丰饶收获（TTN_903t2，dbf 96708）：「将你的英雄的生命值恢复至满值。」
        [LeagueCard("TTN_903t2", 96708, Version = "9841ba110c42")]
        internal static void ConfigureHarvest(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new HealFullTask(EntityType.HERO) };
        }

        // 繁茂似锦（TTN_903t3，dbf 96709）：「使你的法力结晶恢复。」回满这个回合用掉的（RefreshMana 只降
        // RESOURCES_USED；过载锁着的、临时上限照旧，同引擎里每一个 Refresh 的惯例）。
        [LeagueCard("TTN_903t3", 96709, Version = "da7c99c00d2f")]
        internal static void ConfigureFlourish(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => {
                new EffectContext(g, c.Id, s.Id).RefreshMana(c.UsedMana);
            }) };
        }

        // 永恒古树（TTN_903t4，dbf 97457）：5 费 5/5 德鲁伊随从，嘲讽（卡表标签），白板。
        [LeagueCard("TTN_903t4", 97457, Version = "527e5f1c458d")]
        internal static void ConfigureAncient(Card card)
        {
            card.Implemented = true;
        }
    }
}
