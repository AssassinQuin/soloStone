using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 野性之心古夫（AV_205，dbf 66953）：5 费 30 血 5 甲的德鲁伊传说英雄牌。卡表文本「战吼：将你的法力值上限变为20。获得一个空的
    /// 法力水晶。抽一张牌。」
    /// 规则出处（Hearthstone Wiki 的 Wildheart Guff 页和 Mana 页，2026-12-13 下载原页读过；没有蓝贴）：卡面「Battlecry: Set your
    /// maximum Mana to 20. Gain an empty Mana Crystal. Draw a card.」；页面备注「When played, the maximum mana for the player is
    /// increased to 20 instead of 10. This effect remains for the rest of the game even if the player plays another hero card.」
    /// 版本：补丁记录「Patch 22.0.0.126807 (2021-11-30): Added.」「Patch 24.2.2.149417 (2022-09-09): Now reads: "Battlecry: Set your
    /// maximum Mana to 20. Gain an empty Mana Crystal. Draw a card."」「Patch 30.2.0.205267 (2024-08-20): Fixed a bug where if your max
    /// mana was already above 20, Wildheart Guff wouldn't reset it to 20.」——是「设为 20」，不是「至少 20」。
    /// Mana 页：「A player's default maximum mana crystals are 10. This can be increased by some cards, e.g. Wildheart Guff and New
    /// Heights, after which the same rules apply but for the new maximum mana. The cap for permanent mana crystals is 99.」
    /// 上限是控制者身上的 MAXRESOURCES（每回合开始长水晶、各种获得水晶都以它为顶，New Heights 的先例）；「设为」在
    /// Actions/Generic.SetMaxMana。英雄牌换成古夫、护甲、英雄技能换位都是引擎原来就会的。
    /// </summary>
    internal static class WildheartGuff
    {
        /// <summary>
        /// 英雄技能「培育」（AV_205p）和它的两张选项牌：山谷植根（AV_205pb，「抽一张牌。」）、冰雪绽放（AV_205a，「获得一个空的
        /// 法力水晶。」），都是 2 费法术。
        /// </summary>
        internal const string Nurture = "AV_205p", IceBlossom = "AV_205a", ValleyRoot = "AV_205pb";

        [LeagueCard("AV_205", 66953, Version = "170f944b65a3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = StateTaskList.Chain(
                // 战吼：上限设为 20（不是加到 20：30.2.0 的修正记录）。
                new CustomTask((g, c, s, t, k) => Generic.SetMaxMana(c, 20)),
                // 获得一个空的水晶（长出来是空的，同 New Heights）。
                new CustomTask((g, c, s, t, k) => Generic.ChangeManaCrystal(c, 1, false)),
                // 抽一张牌。
                new DrawTask(1)) };
        }

        // 培育（AV_205p，dbf 66954）：2 费英雄技能，卡表文本「抉择：抽一张牌；或者获得一个空的法力水晶。」
        // （「Choose One - Draw a card; or Gain an empty Mana Crystal.」）。选项牌照卡面的顺序在这里声明（card.ChooseOneOptions，
        // 联赛里第一张这样写的抉择牌）：引擎给技能位上的技能列出两个分支，用了哪一个就结算哪一张选项牌。
        [LeagueCard("AV_205p", 66954, Version = "71ff031b56ed")]
        internal static void ConfigureNurture(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power();
            card.ChooseOne = true;
            card.ChooseOneOptions = new[] { ValleyRoot, IceBlossom };
        }

        // 冰雪绽放（AV_205a，dbf 72839）：卡表文本「获得一个空的法力水晶。」（「Gain an empty Mana Crystal.」），2 费法术，
        // 只作为培育的选项出现（引擎把它放在搁置区，选了才结算）。
        [LeagueCard("AV_205a", 72839, Version = "f61272758bc6")]
        internal static void ConfigureIceBlossom(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) => Generic.ChangeManaCrystal(c, 1, false)) };
        }

        // 山谷植根（AV_205pb，dbf 72840）：卡表文本「抽一张牌。」（「Draw a card.」），2 费法术，培育的另一个选项。
        [LeagueCard("AV_205pb", 72840, Version = "df91450e43e4")]
        internal static void ConfigureValleyRoot(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new DrawTask(1) };
        }
    }
}
