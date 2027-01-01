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
    /// 裂魔者库尔特鲁斯（AV_204，dbf 66951）：6 费 30 血 5 甲的恶魔猎手传说英雄牌。卡表文本「战吼：召唤两个1/4并具有突袭的恶魔。（在本局对战中，你的英雄每攻击一次都会提升。）」
    /// 规则出处（Hearthstone Wiki 的 Kurtrus, Demon-Render 页，2026-12-13 下载原页读过；页面没有 Notes）：
    /// <list type="bullet">
    /// <item>卡面「Battlecry: Summon two 1/4 Demons with Rush. (Improved by your hero attacks this game.)」；卡表行带
    /// TAG_SCRIPT_DATA_NUM_1=1，机制标签是「Increment attack」。提升的量页面没有明文，读法是「你的英雄每攻击过一次
    /// +1 攻击」（生命值不变）：卡表的 NUM_1=1 和页外的两处文字都是这个量——TV Tropes 的英雄牌条目「summons two 1/4
    /// Demons with Rush, which have +1 Attack for each time your hero attacked this game」，Hearthpwn 卡页同（页被
    /// Cloudflare 挡住，经搜索摘录读到）。记在汇报里。</item>
    /// <item>补丁 23.0.0.135540（2022-04-05）：「Fixed a bug where Kurtrus, Demon-Render would not upgrade if the attack
    /// did not cause damage (such as attacking into a Divine Shield or a Bulwark of Azzinoth).」——没造成伤害的攻击也算；
    /// 补丁 22.2.0.130051（2022-01-25）对恶魔说的同一条。计数是 Actions/GameCountersRules.HeroAttacks，记录在引擎
    /// 提交攻击的地方（Actions/Attack.cs）。</item>
    /// <item>2022-04-08：「Fixed a bug where Kurtrus, Demon-Render counted times your hero was attacked as well as times
    /// you attacked with your hero.」——只算自己的英雄攻击过，被攻击不算（计数记在攻击方身上）。</item>
    /// </list>
    /// 满场时能召几只召几只（SummonTask 的规则：直接 SummonBlock 在满场会抛 ZoneException，先查 BoardZone.IsFull）。
    /// 战吼随从的身材在召唤之前写好（一场召唤触发会读到的应是升级后的身材，同 StarshipRules.Launch）。
    /// </summary>
    internal static partial class KurtrusDemonRender
    {
        internal const string HeroId = "AV_204", FuryId = "AV_204p", PowerId = "AV_204e", FelbatId = "AV_204t2";

        [LeagueCard("AV_204", 66951, Version = "d539cec18797")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.Power = new Power { PowerTask = SummonDemons };
        }

        // 战吼：召唤两只带突袭的恶魔，攻击力各加英雄攻击过的次数；满场时能召几只召几只。
        private static readonly ISimpleTask SummonDemons = new CustomTask((g, c, s, t, k) =>
        {
            int bonus = GameCountersRules.Of(c, GameCountersRules.HeroAttacks);
            for (int i = 0; i < 2 && !c.BoardZone.IsFull; i++)
            {
                var demon = (Minion)Entity.FromCard(c, Cards.FromId(FelbatId));
                demon.AttackDamage += bonus;   // 升级后的身材先于召唤落好
                Generic.SummonBlock(g, demon, -1, null);
            }
        });
    }
}
