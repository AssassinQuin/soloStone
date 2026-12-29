// MAW_005 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Enchants;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 栽赃者（MAW_005，dbf 77033）：3 费 3/3 的萨满稀有随从，卡表文本「战吼：将3张栽赃牌洗入你对手的牌库。
    /// 当抽到栽赃牌时，使其过载（2）。」
    /// 规则出处（Hearthstone Wiki 的 Framester 页，2026-12-20 下载原页读过）：卡面「Battlecry: Shuffle 3 'Framed'
    /// cards into the opponent's deck. When drawn, they Overload for (2).」；页面没有备注一节，补丁记录只有
    /// 「Patch 24.4.0.150659 (2022-09-27): Added.」；成就（Overload your opponent for 20 Mana with Framester）
    /// 确认过载记在抽牌的对手身上。
    /// 遭遇栽赃（MAW_005t，dbf 86229）：0 费的萨满法术衍生物，「抽到时施放 / 过载：（2）」（卡表行）；
    /// 卡表页面没有备注一节。
    /// 洗牌用 AddCardTo（OP_DECK，3 张），照爆破工头索格伦 WW_372 的写法：引擎的洗牌块、牌库满了放不进的不放。
    /// 抽到时施放照 WW_372t：卡表精简行不带「抽到时施放」的机制标签，Configure 补上 CASTSWHENDRAWN；过载数值
    /// 卡表行自带，也点亮一次不依赖行。引擎的抽牌流程（Actions.Draw）对带 TopdeckTask 的牌，抽进手牌后先挪到
    /// 搁置区再结算；TopdeckTask 里走 Generic.CastSpell 真施放这张法术——过载由施放路径的 OverloadBlock 记在
    /// 抽牌人（施法者）身上，施放完这张牌进墓地。抽到时手牌已经满了（被烧掉）就不结算，和别的抽到时施放的牌一样。
    /// 衍生物的一行（MAW_005t）还没有进 facts/league/tokens.txt：等行生成后补 [LeagueCard]
    /// register(FramedDbfId, FramedId, ConfigureFramed)。
    /// </summary>
    internal static class Framester
    {
        internal const int DbfId = 77033;
        internal const string FramedId = "MAW_005t";

        [LeagueCard("MAW_005", DbfId, Version = "83c9c19c5464")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new AddCardTo(FramedId, EntityType.OP_DECK, 3) };
        }

        // 衍生法术 遭遇栽赃：抽到时施放，过载（2）。
        // 2026-12-20 tools/league/cardgen/LegacyConvert 从旧式登记转标准单卡文件（行为原样，指纹钉 30058faef7f0）。
        [LeagueCard("MAW_005t", 86229, Version = "30058faef7f0")]
        internal static void ConfigureFramed(Card card)
        {
            card.Implemented = true;
            card.Tags[GameTag.CASTSWHENDRAWN] = 1;   // 卡表精简行不带，补上（WW_372t 同一处）
            card.Tags[GameTag.OVERLOAD] = 2;         // 卡表行自带（overload 字段），点亮一次不依赖行
            card.HasOverload = true;                 // 这两个属性是装载时从行里的 215 推出来的，Configure 在那之后跑，
            card.Overload = 2;                       // 一并补上，行万一漏带 215 也不掉过载（OverloadBlock 读属性）
            card.Power = new Power { TopdeckTask = new CustomTask((g, c, s, t, k) => {
                if (s is Spell spell) Generic.CastSpell(c, g, spell, null, 0);
            }) };
        }
    }
}
