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
    /// 永恒者尤顿（TTN_842，dbf 97478）：5 费 4/5 泰坦传说随从。
    /// 卡面文本「战吼：在本局对战的剩余时间内，对敌人施放你每回合抽到的第一张法术牌的复制。」。
    /// 规则出处（Hearthstone Wiki 的 Jotun, the Eternal 页，2026-12-20 下载原页读过）：页面没有备注一节，
    /// 按卡面文本实现；卡面机制标签 Playerbound + 「Triggered effect - whenever you draw a card」，零售卡表里的
    /// 附魔行 TTN_842t1（dbf 101096，「Casts a copy of the first spell you draw each turn at enemies.」）一致。
    /// 读法：挂一张玩家级持续附魔（Generic.AddEnchantmentBlock 挂在控制者身上，写法同深岩矿工布莱恩），
    /// 带 DRAW 触发器（TriggerSource.FRIENDLY，事件目标就是抽到的那张牌，写法同前沿哨所）：抽到且进了手的
    /// 法术，按「每回合第一张」（最近一次施放记在附魔身上的私有标签，联赛私有标签段）施放一张复制——
    /// 施放走 LeagueMageCasts.Cast（效果施放、尽可能以敌人为目标：合法敌人里随机挑，没有合法敌人就
    /// 退回全部合法目标，一个都没有就落空）。抽到但没进手（手牌满烧掉）的不算；「施放即被打出」的
    /// 法术（Cast When Drawn）在触发时已离手，也不算。本体死了附魔还在（Playerbound，本局有效）。
    /// 附魔 TTN_842t1 是运行时构造的定义（联赛 facts 没有这一行，行落地后换正规登记；REV_316 的先例）。
    /// </summary>
    internal static class JotuntheEternal
    {
        private const string EnchantId = "TTN_842t1";
        private const int EnchantDbfId = 101096;
        /// <summary>私有标签：最近一次尤顿施放复制的回合号（联赛私有标签段）。</summary>
        private const GameTag LastCastTurn = (GameTag)32331;

        [LeagueCard("TTN_842", 97478, Version = "fadcef24bffe")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                Generic.AddEnchantmentBlock(g, SwiftnessEnchant, (IPlayable)s, c)) };
        }

        // 持续附魔（TTN_842t1，dbf 101096）：抽到法术时施放它的复制（对敌人）。
        private static Card _swiftness;
        private static Card SwiftnessEnchant => _swiftness ??= BuildSwiftness();

        private static Card BuildSwiftness()
        {
            var raw = new[] {
                new Tag(GameTag.CARDTYPE, (int)CardType.ENCHANTMENT),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, "Jotun's Swiftness"),
                new Tag(GameTag.CARDTEXT, "Casts a copy of the first spell you draw each turn at enemies."),
            };
            var card = new Card(EnchantId, EnchantDbfId, raw, new System.Collections.Generic.Dictionary<PlayReq, int>(),
                System.Array.Empty<string>(), System.Array.Empty<Tag>());
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.DRAW) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask(CastFirstSpellCopy)
                }
            };
            card.Implemented = true;
            return card;
        }

        // 抽牌事件：事件目标 t 是刚抽到的牌。法术且进了手牌才施放；每回合第一张由回合号标记判。
        private static void CastFirstSpellCopy(Game g, Controller c, IEntity s, IPlayable t, TaskStack stack)
        {
            if (!(t is Playable drawn) || drawn.Zone != drawn.Controller.HandZone) return;
            if (!(drawn is Spell)) return;
            if (s[LastCastTurn] == g.Turn) return;
            s[LastCastTurn] = g.Turn;
            LeagueMageCasts.Cast(g, c, s, drawn.Card, LeagueMageCasts.EnemyCandidates(c));
        }
    }
}
