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
    /// 游侠斥候（GDB_841，dbf 110869）：1 费 1/2 猎人普通随从（德莱尼）。卡表文本「在你发现一张牌后，获取一张它的复制。」
    /// 规则出处（Hearthstone Wiki 的 Rangari Scout 页，2026-12-13 下载原页读过；Discover 页同日另读）：
    /// <list type="bullet">
    /// <item>卡面「After you Discover a card, get a copy of it.」；全标签 CLASS=3 COST=1 ATK=1 HEALTH=2
    /// CARDRACE=2 TRIGGER_VISUAL=1——1 费 1/2 的猎人德莱尼，和卡表行（facts/league/wild.json，fp 912e3a3829d3）同。</item>
    /// <item>Notes:「As well as generating copies of Discovered cards that are generated, this card functions with all
    /// types of Discovers. Essentially, if a card says "Discover" and the player picks a card, Rangari Scout generates
    /// a copy of that card.」——三种发现都给：选完进手的（普通发现）、选完施放的（页面的例子「Play Tortollan Primalist.
    /// Rangari Scout will also generate the spell that was cast.」）、选完不进手的其它种（「Play Beaststalker Tavish.
    /// Rangari Scout will generate copies of both Improved Secrets chosen.」——两次发现各给一张）。对面的发现不给：
    /// 卡面说的是「你」发现，触发是 TriggerSource.FRIENDLY（Actions/DiscoverRules 的注释）。</item>
    /// <item>补丁 33.0.0.223542（2025-07-11）：「Rangari Scout now correctly applies the discount from Raptor Herald's
    /// kindred effect to the copy.」——复制的费用跟着选中的那张走；复制走 Generic.Copy，费用状态在 Copy 的路径里照抄
    /// （CostRules.CopyState），这一条引擎的复制路径自己带上，这里不另写。</item>
    /// <item>补丁 31.6.0.216423（2025-02-18）：「Fixed a bug where summoning Rangari Scout with a Discover effect
    /// (like Eternal Servitude) would result in Scout immediately getting a copy of itself.」——选中的牌就是它自己
    /// （这个发现把它召出来）时不给自己复制。引擎里事件在召唤之前发（Actions/DiscoverRules.Complete），它那时还没进场、
    /// 触发没激活，本来就收不到；任务里再按实体拦一道（t.Id == s.Id），把补丁的规则钉在卡自己的文件里。</item>
    /// </list>
    /// 「获取一张它的复制」是进手牌：Generic.Copy 到 Zone.HAND，手牌满了 AddHandPhase 照引擎的规矩烧掉。
    /// 触发挂在 Actions/DiscoverRules.AfterDiscover（TriggerType.AFTER_DISCOVER，「你」按发现的人判：
    /// TriggerSource.FRIENDLY_EVENT_SOURCE，选中的牌是对面的——西塔尔换牌的第二段——也算你的发现），
    /// 任务里的 target 是发现选中的那张牌。
    /// </summary>
    internal static class RangariScout
    {
        [LeagueCard("GDB_841", 110869, Version = "912e3a3829d3")]
        internal static void Configure(Card card)
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            card.Power = new Power
            {
                Trigger = DiscoverRules.AfterDiscover(new CustomTask((g, c, s, t, stack) =>
                {
                    // 补丁 31.6.0：选中的是它自己（这个发现把它召出来）时不给自己复制。
                    if (t == null || t.Id == s.Id) return;
                    Generic.Copy(c, s, t, Zone.HAND);
                }))
            };
        }
    }
}
