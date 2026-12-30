// 银叶草药膏（BAR_318）单卡行为文件：给武器挂「在你的英雄攻击后，抽一张牌」的触发附魔（BAR_318e 运行时构造登记）。
// 挂钩点：LeagueCardAttribute 自动登记；必须持有武器（REQ_WEAPON_EQUIPPED）。
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 银叶草药膏（BAR_318，dbf 62889）：1 费盗贼普通自然法术。
    /// 卡面文本「使你的武器获得“在你的英雄攻击后，抽一张牌。”」。
    /// 规则出处（Hearthstone Wiki 的 Silverleaf Poison 页，下载原页读过）：页面无 Rulings，按卡面文本实现。
    /// 读法：出牌要求持有武器（REQ_WEAPON_EQUIPPED，引擎在合法性检查处闸）；附魔银叶草药膏（BAR_318e，
    /// dbf 62896，本树 facts 无行）挂在当前武器上：英雄攻击后抽一张牌（AFTER_ATTACK、TriggerSource.HERO）。
    /// 触发跟着武器走：武器坏了或被换掉，附魔随旧武器一起没；每刀各发一次（风怒两刀抽两张）。
    /// </summary>
    internal static class SilverleafPoison
    {
        /// <summary>附魔的卡牌 ID：本树 facts 无任何可装载行（dbf 62896 只在零售源表），运行时构造+注册面登记。</summary>
        internal const string GrantId = "BAR_318e";

        [LeagueCard("BAR_318", 62889, Version = "4e1228c37e66")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_WEAPON_EQUIPPED, 0 } });
            // BAR_318e 运行时构造（本树 facts 无行，[LeagueCard] 会因 HasCardTableRow 无行可钉而不可用）：
            // Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表——快照按 FromId 短路、ContinuationRegistry
            // 构造遍历才能键它 Power 图里的委托（REV_316e 的同一条）。
            Cards.DeclareRuntimeDefinition(Grant = BuildGrant());
            card.Power = new Power { PowerTask = new AddEnchantmentTask(GrantId, EntityType.WEAPON) };
        }

        // 构造附魔（BAR_318e，dbf 62896，零售卡表行「After your hero attacks, draw a card.」）：
        // 本树 facts 无行，按行值在本文件构造，Configure 期经 Cards.DeclareRuntimeDefinition 登进卡表；
        // league 行落地后换成正规的 [LeagueCard] 单卡文件登记。
        private static Card Grant { get; set; }

        private static Card BuildGrant()
        {
            var raw = new[] {
                new Tag(GameTag.CARDTYPE, (int)CardType.ENCHANTMENT),
                new Tag(GameTag.COLLECTIBLE, 0),
                new Tag(GameTag.CARDNAME, "Silverleaf Poison"),
                new Tag(GameTag.CARDTEXT, "After your hero attacks, draw a card.")
            };
            var enchant = new Card(GrantId, 62896, raw, new Dictionary<PlayReq, int>(),
                System.Array.Empty<string>(), System.Array.Empty<Tag>());
            enchant.Power = new Power {
                Trigger = new Trigger(TriggerType.AFTER_ATTACK) {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = new DrawTask(1)
                }
            };
            enchant.Implemented = true;
            return enchant;
        }
    }
}
