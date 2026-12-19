using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets.League
{
    /// <summary>
    /// 希希集（TOY_913，dbf 103169）：3 费 4/4 的恶魔猎手传说随从。卡表文本
    /// 「战吼，流放，亡语：随机获取一张初版恶魔猎手卡牌（品相完美）。」
    /// 规则出处（Hearthstone Wiki 的 Ci'Cigi 页，2026-12-19 下载原页读过）：「Battlecry, Outcast, and
    /// Deathrattle: Get a random first-edition Demon Hunter card (in mint condition).」；页面没有备注一节，
    /// 补丁记录的最后一版是 34.6.0.235290（2026-02-09）费用 4→3，本次的三触发一卡版是 30.2.2.206433 定的。
    /// 三个触发各给一张：从手里非两端打出给一张，两端（流放成立，OutcastRules.PlayedFromEdge 引擎自己的判定，
    /// Glide 同一条路）再给一张，亡语给一张。页面 Notes 写明初版池是 11 张（补丁 17.0.0.44222 上线时的
    /// 恶魔猎手牌，此后的削门全部回退）：11 个初版印刷是卡表里独立的卡号，数值（品相完美）就在行里；
    /// 固定小池直接随机取（game.Random + OnRandomHappened，拉斯维克斯的 Prime 同一条路），不登记 OfflinePool。
    /// 近似：这 11 张初版印刷还没有人写行为（双刃斩击、恶魔变形、被禁锢的安塔恩这类），拿到的牌数值是
    /// 初版的、效果是空的；行为补上后这里不用改。缺的卡号已按数量上报（11 张）。
    /// </summary>
    internal static class CiCigi
    {
        internal const int DbfId = 103169;

        // 初版恶魔猎手池（11 张）：卡表里的初版印刷（品相完美：数值回到补丁 17.0.0.44222）。
        private static readonly string[] FirstEdition =
        {
            "TOY_400t3",   // 双刃斩击 Twin Slice（0 费法术）
            "TOY_913t2",   // 战斗邪犬 Battlefiend（1 费 2/2）
            "TOY_913t1",   // 奥达奇战刃 Aldrachi Warblades（3 费 2/3 吸血武器）
            "TOY_401t2",   // 流放者奥图里斯 Altruis the Outcast（3 费 3/2）
            "TOY_400t8",   // 眼棱 Eye Beam（3 费法术，吸血，流放 0 费）
            "TOY_401t",    // 古尔丹之颅 Skull of Gul'dan（5 费法术，流放）
            "TOY_400t6",   // 恶魔变形 Metamorphosis（5 费法术）
            "TOY_400t4",   // 被禁锢的安塔恩 Imprisoned Antaen（5 费 10/6 休眠）
            "TOY_400t7",   // 埃辛诺斯战刃 Warglaives of Azzinoth（5 费 3/4 武器）
            "TOY_913t3",   // 刃缚精锐 Glaivebound Adept（5 费 7/4）
            "TOY_400t5",   // 愤怒的女祭司 Priestess of Fury（7 费 6/7）
        };

        [LeagueCard("TOY_913", DbfId, Version = "8e3d1362b5c9")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    Grant(g, c);
                    if (OutcastRules.PlayedFromEdge((IPlayable)s)) Grant(g, c);
                }),
                DeathrattleTask = new CustomTask((g, c, s, t, k) => Grant(g, c)),
            };
        }

        // 「获取一张」：满手牌按引擎的手牌上限路径烧掉（AddHandPhase）。
        private static void Grant(Game game, Controller controller)
        {
            string pick = FirstEdition[game.Random.Next(FirstEdition.Length)];
            game.OnRandomHappened(true);
            Generic.AddHandPhase(controller, Entity.FromCard(controller, Cards.FromId(pick)));
        }
    }
}
