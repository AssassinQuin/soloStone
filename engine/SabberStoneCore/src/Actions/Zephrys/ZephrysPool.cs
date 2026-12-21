using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>What a wish is for. Zephrys offers the best card of the strongest categories.</summary>
    internal enum WishCategory { BoardClear, Removal, Counter, Survival, Burst, Proactive, DrawGen }

    [Flags]
    internal enum WishFlags
    {
        None = 0,
        /// <summary>Outcome is random: judged on several seeded runs, and lethal only if every run is lethal.</summary>
        Random = 1,
        /// <summary>Retail never finds lethal through this card (wiki: Tundra Rhino, Blessing of Might, Sinister Strike).</summary>
        NeverForLethal = 2,
        /// <summary>Offered only when it can be played this turn (Harrison Jones).</summary>
        ThisTurnOnly = 4,
        /// <summary>Draws cards: not offered when the deck is (nearly) empty.</summary>
        Draws = 8,
        /// <summary>The Battlecry depends on where the minion is played.</summary>
        Positional = 16,
    }

    /// <summary>Which characters a targeted wish is tried on. Pointless targets are skipped to keep the search small.</summary>
    internal enum WishTargets { Enemy, Friendly, Any }

    internal sealed class WishEntry
    {
        internal string Id;
        internal WishCategory Category;
        internal WishFlags Flags;
        internal WishTargets Targets;
        /// <summary>Cheap test on public state; null means always eligible.</summary>
        internal Func<WishView, bool> Gate;
    }

    /// <summary>
    /// Zephrys the Great's pool: Basic and Classic cards as they stood before patch 20.0, without any card that was ever in the
    /// Hall of Fame (wiki Hall_of_Fame roster), without return-to-hand cards (Shadowstep, Youthful and Ancient Brewmaster) and
    /// without Zephrys, curated to the "interesting" cards. The 2020 Priest and Demon Hunter Initiate additions are left out
    /// because the engine has no rows for them. Sources: wiki Template:Zephrys_the_Great_notes (offers and lethal notes),
    /// Blizzard patch notes 15.0.4-30.4, and the Fireplace simulator's candidate list as a cross-check only.
    /// 许愿候选表（152 行）迁到 facts/league/catalogs/zephrys-wishes.json（2026-12-21，engine-ids 清理 W2）：
    /// 每行 {"id", "category", "targets", "flags", "gate"}，category/targets/flags 逐字用上面三个枚举的成员名
    /// （Enum.Parse 严格匹配），gate 是下面 Gates 里登记的门名（愿望成立条件，不是卡 id），没有门就写 null。
    /// 数组顺序即原 Build() 的行序：它是同分时的决胜序（ZephrysWish 按 ThenBy(下标) 排），维护时必须保序。
    /// </summary>
    internal static class ZephrysPool
    {
        private const string Doomsayer = "NEW1_021";

        // 愿望门的登记表：键是门名（写在目录行的 gate 里），值是公开状态的廉价测试；门里不点名卡 id。
        // 各门的出处见文件头（wiki 的 offers/lethal notes 与 15.0.4-30.4 补丁说明）。
        private static readonly Dictionary<string, Func<WishView, bool>> Gates = new(StringComparer.Ordinal)
        {
            ["enemy_minions"] = v => v.EnemyMinions > 0,                   // 敌方场面非空才有意义的清场/点杀
            ["enemy_minions_2plus"] = v => v.EnemyMinions > 1,             // Starfall、Betrayal：对着单个敌人从不提供（16.0）
            ["my_minions"] = v => v.MyMinions > 0,                         // 需要己方场面（Shadowflame、Defender of Argus 等）
            ["minions_on_board"] = v => v.MyMinions + v.EnemyMinions > 0,  // Faceless Manipulator：要有可复制的随从
            ["unfrozen_enemy_minions"] = v => v.UnfrozenEnemyMinions > 0,  // Frost Nova：对冻结的敌人从不提供（17.0）
            ["my_weapon_attack"] = v => v.MyWeaponAttack > 0,              // 要已装备武器（Blade Flurry、Deadly Poison、Southsea Deckhand）
            ["my_hero_attack"] = v => v.MyHeroAttack > 0,                  // Savagery：英雄攻击力大于 0
            ["my_armor"] = v => v.MyArmor > 0,                             // Shield Slam：要有护甲
            ["my_hand_5plus"] = v => v.MyHand >= 5,                        // Twilight Drake：手牌够多才有价值
            ["enemy_weapon"] = v => v.EnemyWeapon,                         // 摧毁敌方武器才成立（Acidic Swamp Ooze、Harrison Jones 等）
            ["enemy_secrets"] = v => v.EnemySecrets > 0,                   // SI:7 Infiltrator：敌方有奥秘
            ["enemy_secret_or_stealth"] = v => v.EnemySecrets > 0 || v.EnemyStealth, // Flare：奥秘或潜行
            ["murlocs"] = v => v.Murlocs,                                  // Hungry Crab：要有鱼人可吃
            ["demons"] = v => v.Demons,                                    // Sacrificial Pact：要有恶魔可献祭
            ["divine_shields"] = v => v.DivineShields,                     // Blood Knight：场上有圣盾可吃
            ["friendly_died_this_turn"] = v => v.FriendlyDiedThisTurn > 0, // High Inquisitor Whitemane：本回合有友方随从死亡
            ["enemy_deck_2plus"] = v => v.EnemyDeck >= 2,                  // Thoughtsteal：对方牌库至少两张才偷
        };

        internal static readonly WishEntry[] Entries = Load();

        private static WishEntry[] Load()
        {
            // 目录缺失、未知门名、未知枚举名都在装载处抛错，不许静默缩表（转录错误在这里爆，不在游戏里错）。
            if (!Loader.Catalogs.TryGet("zephrys-wishes", out var element))
                throw new InvalidOperationException("catalogs: zephrys-wishes is missing from facts/league/catalogs/.");
            var list = new List<WishEntry>();
            foreach (var row in element.EnumerateArray())
            {
                string gateName = row.GetProperty("gate").GetString();
                Func<WishView, bool> gate = null;
                if (gateName != null && !Gates.TryGetValue(gateName, out gate))
                    throw new InvalidOperationException("catalogs: zephrys-wishes names an unknown gate: " + gateName + ".");
                var flags = WishFlags.None;
                foreach (var flag in row.GetProperty("flags").EnumerateArray())
                    flags |= Enum.Parse<WishFlags>(flag.GetString());
                list.Add(new WishEntry
                {
                    Id = row.GetProperty("id").GetString(),
                    Category = Enum.Parse<WishCategory>(row.GetProperty("category").GetString()),
                    Flags = flags,
                    Targets = Enum.Parse<WishTargets>(row.GetProperty("targets").GetString()),
                    Gate = gate,
                });
            }
            return list.ToArray();
        }

        /// <summary>Card draw needs cards left to draw.</summary>
        internal static bool Eligible(WishEntry entry, WishView view) =>
            (!entry.Flags.HasFlag(WishFlags.Draws) || view.MyDeck >= 3) && (entry.Gate == null || entry.Gate(view));

        /// <summary>Documented target exceptions.</summary>
        internal static bool TargetAllowed(WishEntry entry, Controller me, IPlayable target)
        {
            if (target == null) return true;
            bool friendly = target.Controller.Id == me.Id;
            if (entry.Id == "EX1_059" && friendly && IsDoomsayer(target)) return false;
            return entry.Targets switch {
                WishTargets.Enemy => !friendly,
                WishTargets.Friendly => friendly,
                _ => true
            };
        }

        internal static bool IsDoomsayer(IPlayable p) => p.Card.IsSameCardAs(Cards.FromId(Doomsayer));
    }
}
