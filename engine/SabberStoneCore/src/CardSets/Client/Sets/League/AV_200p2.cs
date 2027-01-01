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
    internal static partial class MagisterDawngrasp
    {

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
