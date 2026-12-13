using System.Linq;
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
    /// 魔导师晨拥（AV_200，dbf 66848）：7 费 30 血 5 甲的法师传说英雄牌。卡表文本「战吼：再次施放你在本局
    /// 对战中施放过的每个法术派系的一个法术。」（「Battlecry: Recast a spell from each spell school you've
    /// cast this game.」）。
    /// 规则出处（Hearthstone Wiki 的 Magister Dawngrasp 页，2026-12-13 下载原页读过；页面没有备注）：卡的 wiki
    /// 标签有 Copy、Random、Spell school-related。施放记录引擎本来就在记（对局历史事实的施放记录，本玩家亲手
    /// 施放、结算完成的口径，和诺甘农的智慧 TTN_085 相同）；重放走 LeagueMageCasts 的效果施放（星空投影球
    /// TOY_378 的同一形状，分组从按费用换成按学派）：每个施放过的学派各随机取一个当年施放的定义重放，目标优先
    /// 敌方角色、敌方挑不到就在这张法术的合法目标里挑、一个都没有就落空（引擎对自动施放的既有处理）。
    /// 读法（页面没写，与引擎里 TTN_085「你施放过」的既有口径一致）：只数本玩家亲手施放（从手里打出）并结算
    /// 完成的施放；效果施放、抽到即施放、重放的不算——重放出去的施放也进不了记录，战吼自己不会续发。
    /// 学派标签为 0 的法术不属于任何学派，不计入学派。
    /// 版本：补丁记录「Patch 22.0.0.126807 (2021-11-30): Added.」「Patch 22.0.2.128654 (2021-12-20): Now costs
    /// 7 (Down from 8).」——7 费是现行。英雄牌换成晨拥、得 5 点护甲、技能位换成奥术爆裂（定义行的 380 号
    /// 标签指它）都是引擎原来就会的。
    /// 荣誉击杀是本批的新引擎机制，规则和出处写在 Actions/HonorableKillRules.cs；+2 记在技能实体自己的标签上。
    /// </summary>
    internal static class MagisterDawngrasp
    {
        internal const string ArcaneBurst = "AV_200p2";

        // 卡面文本里的两个数：「造成 2 点伤害」的 2、「Gain +2 damage」的 +2（定义行不带 TAG_SCRIPT_DATA_NUM_1）。
        internal const int BurstDamage = 2, HonorableKillGain = 2;

        /// <summary>本局的荣誉击杀加成（记在技能实体自己身上；技能实体是持久的，不经过 Minion.Reset 和
        /// ChangeEntity，换英雄牌进了搁置区标签也跟着走）。</summary>
        internal const GameTag HonorableKillBonus = (GameTag)32620;

        [LeagueCard("AV_200", 66848, Version = "90ab4de2939c")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, k) =>
            {
                // 战吼：每个施放过的学派各随机重放一个当年的法术；目标候选是敌方角色（「尽可能以敌人为目标」）。
                var candidates = LeagueMageCasts.EnemyCandidates(c);
                foreach (var definition in LeagueMageCasts.PlayerCasts(c)
                    .Where(f => f.SpellSchool > 0)
                    .GroupBy(f => f.SpellSchool)
                    .Select(group => group.ElementAt(g.Random.Next(group.Count())).Definition.ReadDefinition()))
                    LeagueMageCasts.Cast(g, c, s, definition, candidates);
            }) };
        }

        // 奥术爆裂（AV_200p2，dbf 67047）：2 费英雄技能。卡表文本「造成$2点伤害。荣誉消灭：获得+2伤害。」
        // （「Deal 2 damage. Honorable Kill: Gain +2 damage.」；补丁 26.0.0（2023-04-04）起的现行文本，24.2.2
        // 一度是 +1。）卡表行带 HONORABLE_KILL=1（引擎的 GameTag 枚举里没有这个名字，按数字 1920 读）；wiki 页的
        // 全标签还有 TAG_SCRIPT_DATA_NUM_1=2，但生成出的定义行不带它，所以 +2 按卡面文本写成下面的常量（和
        // 英雄技能伤害 2 一样照卡面写的先例，WW_0700 的七颗子弹），数值由 HonorableKillProof 的「2 → 4 → 6」钉住。
        // wiki 标签 Targeted，要目标；伤害走引擎自己的 DamageCharFunc（HeroPowerDamage、HERO_POWER_DOUBLE 照常算），
        // 荣誉击杀的判定在伤害结算处（Actions/HonorableKillRules）。
        [LeagueCard("AV_200p2", 67047, Version = "bc3c4dbc330f")]
        internal static void ConfigureArcaneBurst(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int>
                { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
            card.Power = new Power
            {
                PowerTask = new CustomTask((g, c, s, t, k) =>
                {
                    // 2 点伤害，本局每次荣誉击杀 +2（2 → 4 → 6 …）。
                    int burst = BurstDamage + s[HonorableKillBonus];
                    Generic.DamageCharFunc.Invoke((IPlayable)s, (ICharacter)t, burst, false);
                }),
            };
            // 荣誉击杀：这一下刚好打死目标就 +2（HonorableKillGain），本局都在。
            card.HonorableKillTask = new CustomTask((g, c, s, t, k) =>
            {
                if (s == null) return;
                s[HonorableKillBonus] = s[HonorableKillBonus] + HonorableKillGain;
            });
        }
    }
}
