using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
    /// <summary>卡表的行里没有标签的几组牌（牌族）。0 留给「没有申报」。</summary>
    public enum CardFamily { None = 0, Terran, Zerg, Protoss, Libram }

    /// <summary>
    /// 牌族（E21）：一张牌属于哪一族，由它自己的文件申报，引擎别处只问这里，不写卡牌 ID。
    /// <para>规则出处（Hearthstone Wiki，2026-12-13 下载原页读过）：Faction 一页按职业分三族，「The Zerg faction contains the
    /// Death Knight, Demon Hunter, Hunter, and Warlock classes.」，「The Protoss faction contains the Druid, Mage, Rogue, and
    /// Priest classes.」，「The Terran faction contains the Paladin, Shaman, and Warrior classes.」；卡页的标签表里有 ZERG=1
    /// （坑道虫）、PROTOSS=1（光子炮台、建造水晶塔、护盾充能器）；圣契的标签是 1546=1（智慧、明澈、神性三页）。</para>
    /// <para>卡表（HearthstoneJSON）不导出这几个标签，facts/league/wild.json 的行里没有，所以写卡时在自己的 Configure 里
    /// 申报：FamilyRules.Declare(card, CardFamily.Protoss)。衍生牌也申报（跳虫 SC_010 是异虫）。</para>
    /// <para>没做的：卡页的提示框写着星灵、异虫、人族三族的牌不进任何随机和发现池，除非牌表一开始就有这一族的牌、或者英雄
    /// 就是这一族的。这九张用不到，记在 tracker 第 9 节，等负责人定。</para>
    /// </summary>
    public static class FamilyRules
    {
        // 键是卡的 AssetId（dbfId），一张卡一条，登记表加载时写一次，对局之间不变。写法同 RepeatRules.Declare。
        private static readonly System.Collections.Generic.Dictionary<int, CardFamily> Declared =
            new System.Collections.Generic.Dictionary<int, CardFamily>();

        /// <summary>卡在自己的 Configure 里申报。</summary>
        public static void Declare(Card card, CardFamily family) => Declared[card.AssetId] = family;

        /// <summary>这张卡的牌族；没有申报的是 None。</summary>
        public static CardFamily Of(Card card) =>
            card != null && Declared.TryGetValue(card.AssetId, out CardFamily family) ? family : CardFamily.None;

        public static bool Is(Card card, CardFamily family) => Of(card) == family;

        public static bool Is(IPlayable playable, CardFamily family) => playable != null && Is(playable.Card, family);

        /// <summary>
        /// 「你的〈某族〉〈某种牌〉费用减少 N」的光环：给挂在玩家身上的附魔用（AddEnchantmentTask(…, EntityType.CONTROLLER)）。
        /// 默认管手牌和牌库，所以本局对战一直在，后来拿到的牌也减；只管手牌的（「你的下一张…」那两种）把 zone 换成
        /// AuraType.HAND。only 给了就只看那一种牌型。
        /// </summary>
        internal static Aura CostLess(CardFamily family, int amount, CardType? only = null, AuraType zone = AuraType.HAND_AND_DECK) =>
            new Aura(zone, new Effect(GameTag.COST, EffectOperator.SUB, amount)) {
                Condition = new SelfCondition(p => Is(p, family) && (only == null || p.Card.Type == only))
            };

        /// <summary>
        /// 「打出〈某族〉〈某种牌〉的那一刻撤掉」：挂在玩家身上的附魔的撤销触发器（写法同血帆桨手的 CS3_008e）。
        /// </summary>
        internal static Trigger RemovedWhenPlayed(CardFamily family, CardType? only = null) =>
            new Trigger(TriggerType.PLAY_CARD) {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => Is(p, family) && (only == null || p.Card.Type == only)),
                SingleTask = RemoveEnchantmentTask.Task
            };
    }
}
