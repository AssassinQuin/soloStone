// LEG_CS3_033 的联赛单卡行为文件：[LeagueCard] 反射自动注册，挂钩点见 LeagueCardAttribute。
﻿using System.Linq;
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
    /// 沉睡者伊瑟拉（LEG_CS3_033，dbf 113184）：9 费 4/12 的中立传说龙。卡表文本「战吼：将每种梦境牌各一张置入你的手牌。」
    /// 规则出处（Hearthstone Wiki 的 Ysera the Dreamer 页，2026-12-15 下载原页读过）：卡面「Battlecry: Add one of each Dream
    /// card to your hand.」；页面没有 Notes 一节；卡面的最后一条补丁只改了草稿池的出现率（Patch 24.4.0.150659），不改卡面。
    /// 定义在引擎自带的卡牌文件里，数值和卡表一致，所以联赛没有它的行、没有指纹可钉：挂无版本 [LeagueCard] 自动注册（ULD_208 同一条路）。
    /// 梦境牌是伊瑟拉的五种衍生法术（DREAM_01 到 DREAM_05），引擎里已有定义和行为（EMERALD_DREAM 的 Shaladrassil.cs
    /// 以 [StandardCard] 配置了这五张）。进手的顺序照引擎先例（Shaladrassil 同一读法）洗牌，随机事件记一笔；
    /// 满手时多出来的牌在路上烧掉（Generic.AddHandPhase 自带）。
    /// </summary>
    internal static class YseraTheDreamer
    {
        internal const int DbfId = 113184;
        internal static readonly string[] DreamIds = { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" };

        [LeagueCard("LEG_CS3_033", 113184)]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) => {
                // Delivery order, including overflow, is randomized (Shaladrassil's same reading).
                string[] ids = DreamIds.ToArray();
                for (int i = ids.Length - 1; i > 0; i--)
                {
                    int j = game.Random.Next(i + 1);
                    string swap = ids[i]; ids[i] = ids[j]; ids[j] = swap;
                }
                game.OnRandomHappened(true);
                foreach (string id in ids)
                    Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId(id),
                        new EntityData { [GameTag.DISPLAYED_CREATOR] = source.Id }));
            }) };
        }
    }
}
